"""Py 侧 harness：调 skill + 落盘，供 L1 行为测试读取。

核心实现位于 py_glue/dump_outputs.py；本文件提供测试侧入口。
"""

from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from py_glue import dump_outputs as runner  # noqa: E402

FIXTURES_DIR = ROOT / "tests" / "smoke" / "fixtures"
ARTIFACTS_DIR = ROOT / "artifacts"


def discover_fixtures() -> list[Path]:
    """发现全部夹具（递归扫描已知扩展名，不写死 Lua）。"""
    return runner.discover_fixtures(FIXTURES_DIR)


def run_fixture(fixture: Path, *, attempts: int = 1, model: str = runner.DEFAULT_MODEL):
    return runner.run_fixture(
        ROOT,
        fixture,
        model=model,
        base_url=runner.DEFAULT_BASE_URL,
        api_key=runner._resolve_api_key(None),
        attempts=attempts,
        out_dir=ARTIFACTS_DIR,
        timeout=runner.DEFAULT_TIMEOUT,
        retries=runner.DEFAULT_RETRIES,
    )


def reports_for(fixture: Path, *, model: str = runner.DEFAULT_MODEL) -> list[str]:
    """读取某夹具的报告；文件名含扩展名，避免跨语言同名夹具互相覆盖。"""
    safe_model = runner.safe_model_name(model)
    prefix = runner.artifact_stem(fixture)
    paths = sorted(ARTIFACTS_DIR.glob(f"{prefix}_{safe_model}_*.md"))
    return [p.read_text(encoding="utf-8") for p in paths]


def majority(reports: list[str], predicate) -> bool:
    """存在性断言：3 取 2；不足 3 份时退化为任意一份满足。"""
    if not reports:
        return False
    if len(reports) < 3:
        return any(predicate(r) for r in reports)
    hits = sum(1 for r in reports if predicate(r))
    return hits >= 2
