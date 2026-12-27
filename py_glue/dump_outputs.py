"""枪架：调用 LLM API、重试、落盘原始报告。

冷启动纪律：只喂 SKILL.md + references + fixture，不带任何历史评审输出。
"""

from __future__ import annotations

import argparse
import os
import re
import sys
import time
from pathlib import Path

import requests

ROOT = Path(__file__).resolve().parents[1]
SKILL_MD = ROOT / "SKILL.md"
REFERENCES_DIR = ROOT / "references"
DEFAULT_BASE_URL = "https://wdlink.xyz/v1"
DEFAULT_MODEL = "deepseek-v4.1-flash"
DEFAULT_ATTEMPTS = 1
DEFAULT_MAX_CALLS = 20
DEFAULT_TIMEOUT = 240
DEFAULT_RETRIES = 2

# 夹具扩展名 → Markdown 代码块语言标签。
# 夹具语言不再写死为 Lua：新增语言时只需在这里登记扩展名。
EXTENSION_TO_LANGUAGE = {
    ".lua": "lua",
    ".go": "go",
    ".rs": "rust",
    ".c": "c",
    ".h": "c",
    ".py": "python",
    ".js": "javascript",
    ".ts": "typescript",
    ".java": "java",
    ".cs": "csharp",
    ".fs": "fsharp",
}

# 夹具发现时接受的扩展名集合。
FIXTURE_EXTENSIONS = tuple(EXTENSION_TO_LANGUAGE)


def code_language(fixture: Path) -> str:
    """按扩展名返回代码块语言标签；未知扩展名返回空串（仍渲染为代码块）。"""
    return EXTENSION_TO_LANGUAGE.get(fixture.suffix.lower(), "")


def discover_fixtures(path: Path) -> list[Path]:
    """发现夹具：文件则直接返回，目录则递归扫描已知扩展名。"""
    if path.is_file():
        return [path]
    return sorted(
        p
        for p in path.rglob("*")
        if p.is_file() and p.suffix.lower() in FIXTURE_EXTENSIONS
    )


def artifact_stem(fixture: Path) -> str:
    """夹具的报告文件前缀：含扩展名，避免不同语言的同名夹具互相覆盖。"""
    return f"{fixture.stem}_{fixture.suffix.lstrip('.')}"


def safe_model_name(model: str) -> str:
    """把模型名转成可安全用于文件名的形式。"""
    return re.sub(r"[^A-Za-z0-9._-]", "_", model)


def build_prompt(skill_dir: Path, fixture: Path) -> list[dict]:
    """拼 SKILL 树 + fixture 语料，作为冷启动提示词。"""
    parts = [
        "你是一个执行以下技能的代码评审 agent。请严格遵守下面的技能文档与规则文件。",
        (skill_dir / "SKILL.md").read_text(encoding="utf-8"),
    ]
    ref_dir = skill_dir / "references"
    for ref in sorted(ref_dir.glob("*.md")):
        parts.append(f"--- {ref.name} ---\n" + ref.read_text(encoding="utf-8"))
    system = "\n\n".join(parts)

    code = fixture.read_text(encoding="utf-8")
    user = (
        "评审对象如下（这是本轮唯一语料）：\n\n"
        f"文件：{fixture.name}\n"
        f"```{code_language(fixture)}\n{code}\n```\n\n"
        "请按技能要求输出完整评审报告。"
    )
    return [
        {"role": "system", "content": system},
        {"role": "user", "content": user},
    ]


def _resolve_api_key(explicit_env: str | None = None) -> str:
    names = [explicit_env] if explicit_env else []
    names += ["LLM_API_KEY", "WDLINK_API_KEY", "DEEPSEEK_API_KEY"]
    for name in names:
        if name and os.environ.get(name):
            return os.environ[name]

    # 本地便利：从 DSH 凭据文件读取 refs，不写入仓库。
    cred = Path.home() / ".dsh" / ".credentials.yaml"
    if cred.is_file():
        text = cred.read_text(encoding="utf-8")
        for name in ("WDLINK_API_KEY", "DEEPSEEK_API_KEY"):
            m = re.search(rf"(?m)^\s+{name}:\s*(\S+)", text)
            if m:
                return m.group(1)
    raise RuntimeError(
        "未找到 API key：请设置 LLM_API_KEY（或 WDLINK_API_KEY / DEEPSEEK_API_KEY）"
    )


def call_llm(
    messages: list[dict],
    *,
    base_url: str,
    model: str,
    api_key: str,
    timeout: int = DEFAULT_TIMEOUT,
    retries: int = DEFAULT_RETRIES,
) -> str:
    url = base_url.rstrip("/") + "/chat/completions"
    payload = {
        "model": model,
        "messages": messages,
        "temperature": 0,
        "stream": False,
    }
    headers = {
        "Authorization": f"Bearer {api_key}",
        "Content-Type": "application/json",
    }
    last_err: Exception | None = None
    for attempt in range(retries + 1):
        try:
            resp = requests.post(url, headers=headers, json=payload, timeout=timeout)
            if resp.status_code >= 500:
                raise RuntimeError(f"HTTP {resp.status_code}: {resp.text[:300]}")
            resp.raise_for_status()
            data = resp.json()
            content = data["choices"][0]["message"].get("content") or ""
            if not content.strip():
                raise RuntimeError("模型返回空内容")
            return content
        except Exception as exc:  # noqa: BLE001 - 重试边界
            last_err = exc
            if attempt < retries:
                time.sleep(2 ** attempt)
    raise RuntimeError(f"LLM 调用失败：{last_err}")


def run_fixture(
    skill_dir: Path,
    fixture: Path,
    *,
    model: str,
    base_url: str,
    api_key: str,
    attempts: int,
    out_dir: Path,
    timeout: int,
    retries: int,
) -> list[Path]:
    messages = build_prompt(skill_dir, fixture)
    out_dir.mkdir(parents=True, exist_ok=True)
    paths: list[Path] = []
    safe_model = safe_model_name(model)
    for i in range(attempts):
        content = call_llm(
            messages,
            base_url=base_url,
            model=model,
            api_key=api_key,
            timeout=timeout,
            retries=retries,
        )
        path = out_dir / f"{artifact_stem(fixture)}_{safe_model}_{i}.md"
        path.write_text(content, encoding="utf-8")
        paths.append(path)
    return paths


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="调用 LLM 生成 L1 冒烟测试报告")
    parser.add_argument("--fixtures", default=str(ROOT / "tests" / "smoke" / "fixtures"))
    parser.add_argument("--out", default=str(ROOT / "artifacts"))
    parser.add_argument("--model", default=DEFAULT_MODEL)
    parser.add_argument("--base-url", default=DEFAULT_BASE_URL)
    parser.add_argument("--attempts", type=int, default=DEFAULT_ATTEMPTS)
    parser.add_argument("--max-calls", type=int, default=DEFAULT_MAX_CALLS)
    parser.add_argument("--timeout", type=int, default=DEFAULT_TIMEOUT)
    parser.add_argument("--retries", type=int, default=DEFAULT_RETRIES)
    parser.add_argument("--api-key-env", default=None)
    args = parser.parse_args(argv)

    fixture_arg = Path(args.fixtures)
    fixtures = discover_fixtures(fixture_arg)
    if not fixtures:
        print(f"未找到 fixture：{args.fixtures}", file=sys.stderr)
        return 1
    total = len(fixtures) * args.attempts
    if total > args.max_calls:
        print(
            f"成本阀拦截：计划 {total} 次调用，超过 --max-calls={args.max_calls}",
            file=sys.stderr,
        )
        return 2

    api_key = _resolve_api_key(args.api_key_env)
    out_dir = Path(args.out)
    for fixture in fixtures:
        paths = run_fixture(
            ROOT,
            fixture,
            model=args.model,
            base_url=args.base_url,
            api_key=api_key,
            attempts=args.attempts,
            out_dir=out_dir,
            timeout=args.timeout,
            retries=args.retries,
        )
        for p in paths:
            print(p)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
