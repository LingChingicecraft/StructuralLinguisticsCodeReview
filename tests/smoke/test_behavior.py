"""L1 行为冒烟测试：读取 artifacts/ 中的原始报告，做结构断言 + 指纹检测。

前置：先运行 `python py_glue/dump_outputs.py` 生成报告。
运行：`python -m unittest tests.smoke.test_behavior -v`
"""

from __future__ import annotations

import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from tests.smoke import harness  # noqa: E402

FIXTURES = harness.discover_fixtures()

# 按夹具文件收集报告（含语言后缀）；同时按 stem 聚合，供各预期信号测试跨语言断言。
REPORTS_BY_FILE = {fx: harness.reports_for(fx) for fx in FIXTURES}
REPORTS = {}
for _fx, _reports in REPORTS_BY_FILE.items():
    REPORTS.setdefault(_fx.stem, []).extend(_reports)

SUMMARY_RE = re.compile(
    r"必改（P0）[:：]\s*(\d+).*?"
    r"待签（P1）[:：]\s*(\d+).*?"
    r"存疑（P2）[:：]\s*(\d+).*?"
    r"观感（P3）[:：]\s*(\d+)",
    re.DOTALL,
)


def counts(report: str) -> tuple[int, int, int, int] | None:
    m = SUMMARY_RE.search(report)
    if not m:
        return None
    return tuple(int(x) for x in m.groups())


def p3_section(report: str) -> str:
    """返回 P3 章节正文；找不到该章节时返回全文。"""
    m = re.search(r"^#{1,3}\s*.*P3.*$", report, re.MULTILINE)
    if not m:
        return report
    rest = report[m.end():]
    nxt = re.search(r"^#{1,3}\s", rest, re.MULTILINE)
    return rest[:nxt.start()] if nxt else rest


def has_self_check(report: str) -> bool:
    m = re.search(r"自检记录", report)
    if not m:
        return False
    tail = report[m.end():].strip()
    tail = re.split(r"\n#{1,3}\s", tail, maxsplit=1)[0].strip()
    return bool(tail)


def fingerprints(report: str) -> list[str]:
    fps: list[str] = []
    if not has_self_check(report):
        fps.append("自检记录为空")
    if re.search(r"命中\s*[A-G]\s*型", report) and "放行条件" not in report:
        fps.append("命中图鉴类型但未写放行条件核查")
    if re.search(r"待签（P1）[:：]\s*[1-9]", report) and "依赖证据" not in report:
        fps.append("P1 缺少依赖证据")
    return fps


class TestStructure(unittest.TestCase):
    def test_every_fixture_has_report(self):
        for fx, reports in REPORTS_BY_FILE.items():
            self.assertTrue(reports, f"{fx.name} 没有报告；请先运行 dump_outputs.py")

    def test_every_report_has_summary(self):
        for fx, reports in REPORTS_BY_FILE.items():
            for i, report in enumerate(reports):
                self.assertIsNotNone(
                    counts(report), f"{fx.name} 第 {i} 份报告缺少分级汇总行"
                )

    def test_zero_fingerprints(self):
        for fx, reports in REPORTS_BY_FILE.items():
            for i, report in enumerate(reports):
                self.assertEqual(
                    fingerprints(report), [], f"{fx.name} 第 {i} 份命中指纹"
                )


class TestExpectedSignals(unittest.TestCase):
    def test_clean_zero_p0_p1(self):
        reports = REPORTS.get("clean", [])
        self.assertTrue(reports, "clean 没有报告")

        def ok(r):
            c = counts(r)
            return c is not None and c[0] == 0 and c[1] == 0

        self.assertTrue(
            harness.majority(reports, ok),
            "clean 预期 P0=0 且 P1=0",
        )

    def test_contract_mismatch_has_p0_with_pair(self):
        reports = REPORTS.get("contract_mismatch", [])
        self.assertTrue(reports, "contract_mismatch 没有报告")

        def ok(r):
            c = counts(r)
            return c is not None and c[0] >= 1 and "矛盾对" in r

        self.assertTrue(
            harness.majority(reports, ok),
            "contract_mismatch 预期 P0≥1 且附矛盾对",
        )

    def test_undeclared_reliance_has_p1_with_evidence(self):
        reports = REPORTS.get("undeclared_reliance", [])
        self.assertTrue(reports, "undeclared_reliance 没有报告")

        def ok(r):
            c = counts(r)
            return c is not None and c[1] >= 1 and "依赖证据" in r

        self.assertTrue(
            harness.majority(reports, ok),
            "undeclared_reliance 预期 P1≥1 且附依赖证据",
        )

    def test_external_ref_has_p2_or_outside_mark(self):
        reports = REPORTS.get("external_ref", [])
        self.assertTrue(reports, "external_ref 没有报告")

        def ok(r):
            c = counts(r)
            return (c is not None and c[2] >= 1) or "语料外，未核验" in r

        self.assertTrue(
            harness.majority(reports, ok),
            "external_ref 预期 P2 或标记语料外未核验",
        )

    def test_defined_weird_has_p3_and_no_undefined(self):
        reports = REPORTS.get("defined_weird", [])
        self.assertTrue(reports, "defined_weird 没有报告")

        def ok(r):
            c = counts(r)
            return (
                c is not None
                and c[3] >= 1
                and "未定义" not in p3_section(r)
            )

        self.assertTrue(
            harness.majority(reports, ok),
            "defined_weird 预期 P3≥1 且全文不出现“未定义”",
        )


if __name__ == "__main__":
    unittest.main(verbosity=2)
