"""L0 静态军规检查：仓库自身纪律，不调 LLM，每次 commit 运行。

运行方式（stdlib unittest，无第三方依赖）：
    python -m unittest discover -s tests/static -v
"""

from __future__ import annotations

import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SKILL_MD = ROOT / "SKILL.md"
REFERENCES_DIR = ROOT / "references"

# 入口行数预算：超预算唯一合法动作是下沉，不是删规则。
SKILL_LINE_BUDGET = 150

# KPI 话术：只拦截"要求产出数量"的祈使句，不拦截"不设目标比例"这类否定声明。
KPI_PATTERNS = [
    re.compile(r"至少\s*\d+\s*条"),
    re.compile(r"不少于\s*\d+\s*条"),
    re.compile(r"不低于\s*\d+\s*条"),
    re.compile(r"(必须|应当|需要)[^。\n]{0,6}(找出|报告|给出|产出)\s*\d+\s*条"),
]
KPI_NEGATIONS = ("不设", "没有", "禁止", "不得", "无")

ARCHETYPE_HEADING = re.compile(r"^###\s+([A-G])\s*型[·.、]", re.MULTILINE)
REQUIRED_ELEMENTS = ("画像：", "话术：", "死因：", "放行条件：")

# G 型豁免"话术"要素：G 型的话术就是被复述的已签字注释原文本身，
# 没有一句独立的口头禅可写；强补一句会造出不属于它的识别特征。
# 豁免条件只针对"话术就是签字原文本身"的类型，不是"懒得补"。
EXEMPT_TYPES = {"G": ("话术：",)}


def _skill_text() -> str:
    return SKILL_MD.read_text(encoding="utf-8")


class TestSkillEntry(unittest.TestCase):
    def test_skill_md_budget(self):
        n = len(_skill_text().splitlines())
        self.assertLessEqual(
            n,
            SKILL_LINE_BUDGET,
            f"入口超预算：{n} 行（预算 {SKILL_LINE_BUDGET}）",
        )

    def test_skill_frontmatter(self):
        text = _skill_text()
        self.assertTrue(text.startswith("---\n"), "SKILL.md 缺少 YAML frontmatter")
        end = text.find("\n---\n", 4)
        self.assertNotEqual(end, -1, "SKILL.md frontmatter 未闭合")
        front = text[4:end]
        self.assertRegex(front, r"(?m)^name:\s*\S+", "frontmatter 缺少 name")
        self.assertRegex(front, r"(?m)^description:\s*\S+", "frontmatter 缺少 description")

    def test_skill_keeps_hard_gates(self):
        text = _skill_text()
        self.assertIn("语料边界", text, "入口缺少硬性语料边界")
        self.assertIn("生成顺序", text, "入口缺少 §0 生成顺序")
        self.assertIn("加载地图", text, "入口缺少加载地图")

    def test_loading_map_targets_exist(self):
        text = _skill_text()
        for rel in re.findall(r"`(references/[A-Za-z0-9_\-]+\.md)`", text):
            self.assertTrue(
                (ROOT / rel).is_file(),
                f"加载地图引用的文件不存在：{rel}",
            )


class TestReferenceIntegrity(unittest.TestCase):
    def test_completeness_clause(self):
        files = sorted(REFERENCES_DIR.glob("*.md"))
        self.assertTrue(files, "references/ 下没有规则文件")
        for f in files:
            text = f.read_text(encoding="utf-8")
            self.assertIn("单独阅读不完整", text, f"{f.name} 缺少完整性条款")
            self.assertIn("SKILL.md", text, f"{f.name} 的完整性条款未指向 SKILL.md")

    def test_archetype_four_elements(self):
        text = (REFERENCES_DIR / "archetypes.md").read_text(encoding="utf-8")
        headings = list(ARCHETYPE_HEADING.finditer(text))
        self.assertTrue(headings, "archetypes.md 中未找到任何图鉴类型")
        for i, m in enumerate(headings):
            start = m.start()
            end = headings[i + 1].start() if i + 1 < len(headings) else len(text)
            section = text[start:end]
            exempt = EXEMPT_TYPES.get(m.group(1), ())
            for elem in REQUIRED_ELEMENTS:
                if elem in exempt:
                    continue
                self.assertIn(
                    elem,
                    section,
                    f"{m.group(1)} 型缺少要素：{elem}",
                )


class TestNoKpi(unittest.TestCase):
    def test_no_kpi(self):
        targets = [SKILL_MD, *sorted(REFERENCES_DIR.glob("*.md"))]
        for f in targets:
            for lineno, line in enumerate(f.read_text(encoding="utf-8").splitlines(), 1):
                if any(neg in line for neg in KPI_NEGATIONS):
                    continue
                for pat in KPI_PATTERNS:
                    self.assertIsNone(
                        pat.search(line),
                        f"{f.name}:{lineno} 命中 KPI 话术：{pat.pattern}",
                    )


if __name__ == "__main__":
    unittest.main(verbosity=2)
