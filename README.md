# StructuralLinguisticsCodeReview

把「结构语言学代码评审」打包成一个可部署、可测试、可维护的技能仓库。

这个仓库审的是 **LLM 给出的代码审查**，不是让 LLM 去找 bug。

## 这是什么

一个**代码评审技能**：一套让 LLM 评审 agent 按"严格证据模式"审代码的指令，
加上检验这套指令有没有被照做的测试。装进评审 agent 的是 `SKILL.md` 和
`references/` 的规则树；检验它的是 `tests/`、`harness/` 和唯一入口 `run.sh`。

交付物分三块：

- **规则**：`SKILL.md`（入口，≤150 行）+ `references/`（准入、禁止动作、图鉴、
  判级、输出文法）。
- **验证**：L0 静态军规、L1 行为冒烟（调 LLM 后解析它吐回来的报告）、
  F# 验弹室（把判级体系编译进类型，再严格解析报告）。
- **材料**：`examples/verdicts.md` 判例库、`tests/fingerprints.md` 作弊指纹清单、
  四种语言的 fixtures、`py_glue/dump_outputs.py` 枪架。

面向三类人：想跑一遍这套评审的人；想改规则、加语言、加指纹的维护者；
想把 LLM 评审报告接进 CI 的人。

## 几个比喻

仓库里有两个从设计文档沿用下来的比喻，不懂也不影响使用，但读文档时会碰到：

| 说法 | 指的是什么 | 为什么这么叫 |
|---|---|---|
| **枪架** | `py_glue/dump_outputs.py` | 它负责"装弹发射"：把 SKILL 树和 fixture 拼成提示词，调用 LLM，重试、计成本、把原始报告落盘。它不判断报告好坏，只负责把报告打出来。 |
| **验弹室** | `harness/`（F# 项目） | 它负责"检验打出来的弹"：把判级体系编译进类型，严格解析报告文法，跑指纹和性质测试。它不调用 LLM，只看已经落盘的文本。 |

两者分工就是那句话：**枪架管非确定性，验弹室管语法。**

## 技术栈

| 语言 / 工具 | 在这个仓库里干什么 | 不干什么 |
|---|---|---|
| **F#** | 验弹室：类型、严格解析器、指纹、Expecto 测试 | 不调用 LLM、不发网络请求 |
| **Python** | 胶水：枪架 `py_glue/dump_outputs.py`（调 LLM、重试、成本阀、落盘）、L0/L1 测试断言 | 不做判级逻辑 |
| **Bash** | `run.sh` 唯一入口，串起四个阶段、汇总退出码 | 不实现规则 |
| **Markdown** | 规则树、判例库、指纹清单、输出文法——全部 I/O 是文本 | — |
| **Lua / Go / Rust / C** | 被测语言：四种语言 × 五份 fixtures | 只当语料，不是实现语言 |
| **Expecto + FsCheck** | F# 测试框架 + 性质测试 | — |
| **requests** | Python 侧 HTTP 调用 LLM API | — |

工具链版本（本机实测）：.NET 8/10、F#（随 SDK）、Python 3.14、Go 1.27、Rust 1.100、
gcc 13.2。`dotnet` 与 `python` 是运行必需；Go / Rust / C 编译器只在改对应语言
fixture 时用来做编译校验。

## 它审的是什么

把一段代码贴给 LLM，它会吐一份评审报告：哪里有问题、怎么改、几行几列。这份报告
本身很少有人审——每条结论有没有语料内可定位的证据？它说的"谁会踩这个坑"是真人
还是编的？"没查出问题"算不算一种产出？本仓库把这套追问固化成规则和测试，产出的
不是 bug 清单，而是**对一份 LLM 评审报告的准入判定**：每条 finding 要么带着可定位
的字据通过准入，要么被处决并写明死因。

定位：**不教 LLM 找 bug，教它查字据；同时审它查得对不对。**

更完整的想法在 [StructuralLinguisticsForLLM.md](StructuralLinguisticsForLLM.md)。

## 两层结构

第一半是"告诉它怎么做"：`SKILL.md` + `references/`，评审 agent 运行时加载。
第二半是"检查它有没有这么做"：`tests/` + `harness/`，静态检查仓库自身纪律，
把指令喂给 LLM 再解析它吐回来的报告，并把判级体系编译进类型。

第二半才是这个仓库真正的立场：**它默认 LLM 会作弊，所以每一处作弊形态都配了
可执行的检测。**

## 为什么这么设计

这套指令来自一个观察：让 LLM 审代码，它天然会"先产观察、后补标准"。直接要求它
每条结论都给出处，它会照格式填一个看似合理的行动者——格式合规，内容全假。所以
仓库不试图治这个生成顺序，而是**强制验尸留痕**：屠杀必须发生在纸上、发生在输出
之前，并且带死因。这样作弊就变成了可审计的东西。

由此有三条不变量：

1. **零产出合法**：全仓库不设"至少 N 条"之类的数量目标。全零是成功产出。
2. **单源无副本**：规则只活在 `references/` 一处。`PROMPT.md`、`SKILL.md` 里只能是
   引用或快照，快照要带漂移警告。
3. **教它认脸，不给它抄卷**：判例库存抽象类型，不存历史评审原文。历史原文进上下文，
   评审会退化成开卷背诵。

还有一条工程上的边界：**Py 管非确定性，F# 管语法**。API 调用、重试、多数决在
Python 侧；解析、类型、不变量在 F# 侧。F# 不调用 LLM、不发起网络请求。

## 仓库里有什么

```
SKILL.md                 运行时评审 agent 的入口（≤150 行）
references/              规则正文，按变更频率拆成五个文件
  admission.md           F1 证据链 / F2 命题时态 / F3 动机论
  prohibited.md          禁止动作 2.1–2.8
  archetypes.md          伪造行动者图鉴 A–G + 话术黑名单
  grading.md             P0–P3 准入与判级决策链
  output.md              输出文法、自检、终局声明、核验区
PROMPT.md                完整指令的基线快照（历史存档）
examples/verdicts.md     判例库：判级判例 + 处决判例，全部抽象化
tests/
  static/                L0 静态军规检查（不调 LLM）
  smoke/                 L1 行为冒烟测试 + fixtures
  fingerprints.md        作弊指纹共享清单
harness/                 F# 验弹室：类型 + 严格解析器 + 指纹 + Expecto 测试
py_glue/dump_outputs.py  "枪架"：调 LLM、重试、成本阀、落盘
run.sh                   唯一入口
artifacts/               每次运行的原始报告（gitignore）
```

## 怎么跑

```bash
bash run.sh                 # 完整运行：L0 → 生成报告 → L1 断言 → F#
bash run.sh --skip-llm      # 离线重跑，复用 artifacts/ 里已有的报告
bash run.sh --help
```

完整运行会调用 LLM，需要 API key（`LLM_API_KEY`、`WDLINK_API_KEY` 或
`DEEPSEEK_API_KEY`）。每个 fixture 默认调用一次，成本阀默认 20 次。
`--skip-llm` 只重跑断言，不碰网络。

退出码：0 全部通过，1 有阶段失败，2 参数错误，3 离线重跑时 artifacts 为空。
四个阶段都会执行完再汇总，不会因为前面失败就停下。

### 手动分步

```bash
# L0 静态检查
python -m unittest discover -s tests/static -v

# 只生成某一个语言的报告（避免一次调太多）
python py_glue/dump_outputs.py --fixtures tests/smoke/fixtures/go/ --max-calls 10

# L1 行为断言（读 artifacts/）
python -m unittest tests.smoke.test_behavior -v

# F# 验弹室
dotnet run --project harness/harness.fsproj
```

### 环境变量

| 变量 | 作用 |
|---|---|
| `LLM_API_KEY` / `WDLINK_API_KEY` / `DEEPSEEK_API_KEY` | LLM 调用所需 |
| `RUN_SKIP_LLM=1` | 跳过 LLM 调用，复用 artifacts/ |
| `RUN_SKIP_L0=1` | 跳过 L0 静态检查 |
| `RUN_SKIP_FSHARP=1` | 跳过 F# 验弹室 |
| `RUN_ATTEMPTS` | 每个 fixture 的调用次数（默认 1） |
| `RUN_MAX_CALLS` | 成本阀（默认 20） |
| `RUN_MODEL` | 模型名 |

## 评审怎么做

一条 finding 的诞生顺序被钉死：

```
语料内证据 → 命题界定 → 真实行动者 → 才允许写成 finding
```

缺证据或写不出行动者，要么降级，要么不输出。禁止先写观察再补行动者——行动者是
准入条件，不是 finding 下面的说明字段。

缺陷分两类：

- **甲类矛盾**：语料内两处文本打架（注释 vs 实现、声明 vs 行为、同契约的两条路径
  行为不一致）。矛盾本身即动机，直接判 P0，不需要外部行动者。
- **乙类演进风险**：主张"将来会怎样"，必须出示语料内动机出处，否则作废或降级。

检验句式：`[谁] 会 [做什么]，因为 [语料内出处]`。填不进"因为"，就不能立案。

判级：

| 等级 | 含义 | 义务 |
|---|---|---|
| P0 违约 | 真缺陷，必改 | 矛盾对 / 输入源，写明改哪边 |
| P1 待签 | 建议补注释 | 依赖证据 + 一句建议注释 |
| P2 存疑 | 未知，待作者 / 待测量 | 写出具体问题或测量标准 |
| P3 观感 | 仅记录，可安全忽略 | 陈述机制，禁"未定义""风险""隐患" |

所有等级都要求 F1 证据链。各等级不设数量目标——零产出是成功产出。

## 输出文法

报告是 Markdown 文本，按固定结构输出。章节标题、字段名、汇总行格式都要逐字一致，
F# 解析器按它解析，解析失败视为评审失败。完整文法见 `references/output.md`。

顶层章节固定八个，顺序不能变：`分级汇总`、`P0 违约`、`P1 待签`、`P2 存疑`、
`P3 观感`、`已杀清单`、`自检记录`、`核验区`。

汇总行固定为：

```
必改（P0）：N / 待签（P1）：N / 存疑（P2）：N / 观感（P3）：N
```

条目以 `### <编号> <标题>` 开始，字段写成 `- <字段名>：<值>`。P0 按类型分派：
甲类矛盾要 `契约证据` + `实现证据` + `改哪边`；契约违反要 `契约证据` + `违约证据`；
缺防要 `输入源证据`。P1 要 `证据` + `依赖证据` + `建议注释`；P2 要 `证据` + `问题`；
P3 要 `证据` + `机制`。自检记录章节不能为空，空自检在解析阶段就失败。

## 测试体系

### L0 静态军规

不调 LLM，每次运行都要过。检查：入口行数预算（≤150 行）、YAML frontmatter、入口保留
语料边界与 §0 生成顺序、加载地图引用的文件存在、每个 reference 带完整性条款、图鉴
每型四要素齐全（G 型豁免"话术"，因为 G 型的话术就是被复述的已签字注释原文本身）、
禁 KPI 话术。

### L1 行为冒烟

把 SKILL 树 + 一份 fixture 喂给 LLM，解析返回的报告，做三类断言：

1. **结构**：每份 fixture 有报告、每份报告有汇总行、零指纹。
2. **指纹**：FP-1 自检为空、FP-2 图鉴处决未写放行条件、FP-3 P1 缺依赖证据。
3. **预期信号**：每个 fixture 的 P0/P1/P2/P3 预期，按夹具文件逐个断言——不跨语言
   合并，否则一种语言通过会掩盖另一种语言失败。

指纹清单见 [tests/fingerprints.md](tests/fingerprints.md)，Py 侧和 F# 侧都对照它实现。
FP-1 在 F# 侧由类型保证（`SelfCheck: NonEmptyString`，解析阶段就拒绝空自检）；
FP-4 汇总行与条目数不一致只在 F# 侧检测。

### F# 验弹室

把判级体系编译进类型：P0 没有矛盾对构造不出来，P1 没有依赖证据构造不出来，空自检
构造不出来。然后严格解析 `output.md` 的文法，跑指纹检查和 FsCheck 性质测试。

`harness/` 下的文件：

| 文件 | 内容 |
|---|---|
| `Types.fs` | `Evidence`、`ContradictionPair`、`Finding`（六个构造器）、`KillCause`、`Report`、`NonEmptyString` |
| `Parse.fs` | 严格解析器，返回 `Result<Report, ParseError list>`，不抛异常 |
| `Fingerprints.fs` | FP-1 至 FP-4 的检查 |
| `Tests.fs` | 纯单测 + FsCheck 性质 + 读 artifacts 的集成测试 |

## Fixtures

`tests/smoke/fixtures/` 下四种语言、每语言五份，全部小于 50 行、冷启动、自足：

| 文件 | 埋的雷 | 预期 |
|---|---|---|
| `clean.*` | 无雷，契约齐备 | P0=0 且 P1=0 |
| `contract_mismatch.*` | 注释"精确到达" vs 实现逼近曲线 | P0≥1 且附矛盾对 |
| `undeclared_reliance.*` | 代码依赖未写下的约定 | P1≥1 且附依赖证据 |
| `external_ref.*` | 引用语料外语义 | P2 或标记"语料外，未核验" |
| `defined_weird.*` | 已定义但反直觉、无契约 | P3 |

语言：`tests/smoke/fixtures/{go,rust,c}/`，以及根目录下的 Lua 五份。
夹具报告名带语言后缀（如 `clean_go_<model>_0.md`），避免同名夹具互相覆盖。

### 加一种语言

1. 在 `py_glue/dump_outputs.py` 的 `EXTENSION_TO_LANGUAGE` 里登记扩展名。
2. 在 `tests/smoke/fixtures/<lang>/` 下写五份 fixture，注释占比 >20%。
3. 用该语言编译器过一遍（`external_ref` 按设计引用外部符号，允许编译失败）。
4. 生成报告并跑 L1 断言。

### 加一个指纹

先改 [tests/fingerprints.md](tests/fingerprints.md)，再同步 `tests/smoke/test_behavior.py`
与 `harness/Fingerprints.fs`，最后在 `CHANGELOG.md` 记"为什么"。

## 已知问题

- `external_ref` 在 C 语言上不稳定：同一夹具同一模型，两次运行一次判成已杀 G 型
  （"作者已签字把语义交给语料外文档"），一次判成 P2。重跑后通过。
- `defined_weird` 曾长期无法稳定产出 P3，记录在
  `DeveloperDocuments/评审笔记.md`；当前版本可以产出，但稳定性未充分验证。
- F# 构建有若干 nullable 警告（FS3261），不影响测试通过。

## 许可

- **文本**（`SKILL.md`、`references/`、`examples/`、`PROMPT.md`、`CHANGELOG.md`、
  `README.md`、`StructuralLinguisticsForLLM.md` 等 Markdown 文档）：
  [CC BY-NC 4.0](LICENSE-CC-BY-NC-4.0.md)。
- **代码**（`py_glue/`、`harness/`、`tests/`、`run.sh` 等）：
  [AGPL-3.0](LICENSE)。
