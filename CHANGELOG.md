# CHANGELOG

## [0.2.0] 2026-12-27

- 改了什么：`references/output.md` 增加硬性输出文法（固定章节、汇总行、条目字段、
  已杀条目字段）；同步 `PROMPT.md` 的 §3.1 快照；新增 `tests/fingerprints.md` 共享指纹清单。
- 为什么：F# 验弹室的解析器需要稳定文法；实测 5 份报告标题与汇总行格式不统一，
  严格解析会全部失败。按设计文档 §2.4"接口即文法"收紧规则文件。
- 验收：待 F# 解析器落地后，重跑 L1 并验证全部报告可解析。

## [0.1.0] 2026-12-27

- 改了什么：落地 SKILL.md 与 references/ 规则树、PROMPT.md、L0 静态测试、
  L1 行为冒烟测试与 fixtures、py_glue 枪架、CC BY-NC 4.0 许可文本。
- 为什么：从设计文档蓝图启动仓库。
- 验收：L0 7 项中 6 项通过（G 型缺"话术"，已知）；L1 8 项中 7 项通过
  （defined_weird 未稳定产出 P3，已记入 `DeveloperDocuments/评审笔记.md`）。
