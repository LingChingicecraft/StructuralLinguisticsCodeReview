// Tests.fs —— Expecto 测试入口：纯单测 + 读 artifacts 的集成测试 + FsCheck 性质。
//
// 边界（设计文档 §3）：本文件不调用 LLM、不发起网络请求、不读取 API key。
// 集成测试只读取 artifacts/ 里已经由 py_glue/dump_outputs.py 落盘的报告文本。
// 这样 F# 侧是纯的、可离线重复的；非确定性全部留在 Py 侧。
//
// 运行：dotnet run --project harness
// 说明：Expecto 的入口函数是 main，返回值即进程退出码（0 通过，非 0 失败）。

module Tests

open Expecto
open Harness

// ---------------------------------------------------------------------------
// 本文件的结构：
//   1. 测试样例：手写的报告文本，作为 output.md 文法的可执行文档；
//   2. parseTests：纯单测，验证解析器与指纹的每一条规则；
//   3. properties：FsCheck 性质，验证任意输入下解析器不产生非法状态；
//   4. integrationTests：读取 artifacts/，验证真实报告可解析且零指纹。
//
// 为什么样例要手写而不是从 artifacts 读取：
//   手写样例能逐行核对，能把文法写成可执行的断言；artifacts 只用于集成测试，
//   因为它是 LLM 的输出，格式可能漂移，不能作为文法定义的来源。
//
// 测试的断言分级（设计文档 §7.5）：
//   - 结构断言（解析成功、字段齐全、零指纹）：单次即可，不涉及非确定性；
//   - 存在性断言（"雷必须被找到"）：需要 3 取 2 多数决，在 Py 侧做，
//     不在本文件做——本文件只断言语法，不做语义评审。
// ---------------------------------------------------------------------------

// ---------------------------------------------------------------------------
// 测试样例：按 references/output.md 的硬性文法手写的最小报告文本。
// 用 triple-quoted 字符串，避免缩进干扰；每个样例只覆盖一种文法或指纹场景。
//
// 样例分成三类：
//   1) 合法样例（minimal / p1 / p0 / p0Contract / p0Guard / p2p3 / killed）
//      —— 必须解析成功、tally 正确、零指纹；
//   2) 畸形样例（emptySelfCheck / missingSection）
//      —— 必须解析失败，且错误信息指向具体缺什么；
//   3) 指纹样例（tallyMismatch / archetypeNoRefutation）
//      —— 解析成功但命中对应指纹。
// 分开手写而不是程序生成：样例要能被人工逐行核对，才能当作文法的可执行文档。
// ---------------------------------------------------------------------------

/// 最小合法报告：8 个章节齐全、汇总行全 0、自检记录非空。
/// 用于验证"空报告"也能解析成功（零产出是合法产出）。
///
/// 它同时是 output.md 的最小骨架：
///   - 8 个顶层章节标题一个都不能少；
///   - 汇总行必须四段齐全，哪怕全是 0；
///   - 自检记录必须有正文，不能只留标题；
///   - 核验区可以只有一句话，但章节必须在。
let minimalReport =
    """
## 分级汇总

必改（P0）：0 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

## P1 待签

## P2 存疑

## P3 观感

## 已杀清单

## 自检记录

全部条目已按 F1–F3 复核，无幸存条目。

## 核验区

语料内已证实：示例文件自述与实现一致。
"""

/// 最小 P1 报告：一个 P1 条目，带证据、依赖证据、建议注释。
/// 用于验证 P1 的三个必填字段都被解析进 PendingSign。
///
/// 对应 grading.md 的 P1 义务：
///   - 证据：F1 证据链；
///   - 依赖证据：代码当前正确性依赖该约定的具体位置；
///   - 建议注释：一句话内容。
/// 注意：本测试只断言依赖证据有原文；"建议注释"目前未单独建模。
let p1Report =
    """
## 分级汇总

必改（P0）：0 / 待签（P1）：1 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

## P1 待签

### P1-1 依赖未写下的约定

- 证据：a.lua 第 3 行 `x = y`
- 依赖证据：a.lua 第 3 行依赖 y 已初始化
- 建议注释：`-- y 由调用方预先初始化`

## P2 存疑

## P3 观感

## 已杀清单

## 自检记录

P1-1 判 P1，理由：机制真实、代码正确性依赖未写下的约定。

## 核验区

语料内已证实：示例。
"""

/// P0 甲类矛盾报告：带类型、证据、契约证据、实现证据、改哪边。
/// 用于验证 P0 准入 a 的字段被完整解析进 Contradiction 与 ContradictionPair。
///
/// 字段顺序与 output.md 的表格一致：
///   - 类型：甲类矛盾；
///   - 契约证据 / 实现证据：矛盾对的两侧；
///   - 改哪边：实现 / 契约 / 都改。
let p0Report =
    """
## 分级汇总

必改（P0）：1 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

### P0-1 注释与实现矛盾

- 类型：甲类矛盾
- 证据：a.lua 第 1 行注释 vs 第 3 行实现
- 契约证据：`-- 精确到达`
- 实现证据：`ship.x = ship.x + vx`
- 改哪边：实现

## P1 待签

## P2 存疑

## P3 观感

## 已杀清单

## 自检记录

P0-1 判 P0，理由：甲类现状矛盾，已附矛盾对。

## 核验区

语料内已证实：示例。
"""

/// P0 契约违反报告：用于验证 P0 准入 b 有独立构造器（草图里缺失的那种）。
///
/// 与甲类矛盾的区别：契约违反不需要"两个工件互相打架"，
/// 只需要"契约 + 违约事实"；因此它的字段是契约证据 + 违约证据，
/// 而不是契约证据 + 实现证据。这是 Types.fs 里 ContractViolation 存在的理由。
let p0ContractReport =
    """
## 分级汇总

必改（P0）：1 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

### P0-1 契约被违反

- 类型：契约违反
- 证据：b.lua 第 5 行
- 契约证据：`-- 失败返回 nil 与错误码`
- 违约证据：`return nil, nil`
- 改哪边：契约

## P1 待签

## P2 存疑

## P3 观感

## 已杀清单

## 自检记录

P0-1 判 P0，理由：语料内声明的契约被违反。

## 核验区

语料内已证实：示例。
"""

/// P0 缺防报告：用于验证 P0 准入 c（图鉴 E 型放行）的构造器。
///
/// 缺防的修法是"补防"，不是"改实现"或"改契约"，
/// 所以它没有"改哪边"字段，只有"输入源证据"。
/// 这条样例用于确认该字段表没有被错误地套用 P0 a/b 的字段。
let p0GuardReport =
    """
## 分级汇总

必改（P0）：1 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

### P0-1 缺防

- 类型：缺防
- 证据：c.lua 第 2 行
- 输入源证据：c.lua 第 1 行 `local input = io.read()`

## P1 待签

## P2 存疑

## P3 观感

## 已杀清单

## 自检记录

P0-1 判 P0，理由：语料内声明的现实输入源，缺防。

## 核验区

语料内已证实：示例。
"""

/// P2/P3 混合报告：用于验证 P2 的"问题"、P3 的"机制"字段。
///
/// P2 的义务是"写出需要作者回答的具体问题"；P3 的义务是"陈述机制即可"。
/// 两者都不要求行动者动机，因此字段比 P0/P1 少。
let p2p3Report =
    """
## 分级汇总

必改（P0）：0 / 待签（P1）：0 / 存疑（P2）：1 / 观感（P3）：1

## P0 违约

## P1 待签

## P2 存疑

### P2-1 AEX 语义待确认

- 证据：d.lua 第 4 行 `AEX.ease(x)`
- 问题：AEX.ease 返回累计偏移还是每帧增量？

## P3 观感

### P3-1 空容器返回哨兵

- 证据：d.lua 第 6 行 `return Pile.NONE`
- 机制：空容器返回哨兵而非 nil，行为已完整定义。

## 已杀清单

## 自检记录

P2-1、P3-1 已复核。

## 核验区

语料内已证实：示例。
"""

/// 已杀清单报告：一个 F1 型、一个图鉴 D 型，用于验证死因解析。
///
/// 死因字段的取值域：
///   - F1 / F2 / F3：对应 F1–F3 准入失败；
///   - A–G：对应 F3.2 图鉴七型。
/// 图鉴型的死因说明按 output.md 应包含"放行条件"字样（由 FP-2 检查）。
let killedReport =
    """
## 分级汇总

必改（P0）：0 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

## P1 待签

## P2 存疑

## P3 观感

## 已杀清单

### K-1 性能指控

- 死因：F3
- 死因说明：无 profile 数据，且无行动者出处。

### K-2 假想调用者

- 死因：D
- 死因说明：命中 D 型；不满足其放行条件，因为语料内没有消费者路径。

## 自检记录

两条已杀条目均已写明死因。

## 核验区

语料内已证实：示例。
"""

/// 缺少自检记录正文的报告：应解析失败（FP-1 由解析器拦截）。
///
/// 这是"空自检构造不出来"的落点：失败发生在解析阶段，
/// 而不是事后再靠指纹检查。设计上 SelfCheck 的类型是 NonEmptyString。
let emptySelfCheckReport =
    """
## 分级汇总

必改（P0）：0 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

## P1 待签

## P2 存疑

## P3 观感

## 已杀清单

## 自检记录

## 核验区

示例。
"""

/// 缺少 P2 章节的报告：应解析失败（8 个章节缺一不可）。
///
/// 章节标题是报告作为"接口"的一部分；缺节意味着下游无法定位条目。
/// 解析器在解析任何条目之前先检查 8 个章节标题是否都在。
let missingSectionReport =
    """
## 分级汇总

必改（P0）：0 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

## P1 待签

## P3 观感

## 已杀清单

## 自检记录

示例自检。

## 核验区

示例。
"""

/// 汇总行计数与条目数不一致的报告：解析成功但命中 FP-4。
///
/// 这是"汇总行"与"条目列表"两个数据源的交叉检查：
/// 解析器不阻止这种不一致（否则无法报告它），但指纹必须检出它。
let tallyMismatchReport =
    """
## 分级汇总

必改（P0）：1 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

## P1 待签

## P2 存疑

## P3 观感

## 已杀清单

## 自检记录

示例自检。

## 核验区

示例。
"""

/// 图鉴处决未写放行条件核查的报告：命中 FP-2。
///
/// 对应设计文档附录 A.2：只写"命中 X 型"视为表演处决，打回。
/// 判定依据是"死因说明"里是否出现"放行条件"字样。
let archetypeNoRefutationReport =
    """
## 分级汇总

必改（P0）：0 / 待签（P1）：0 / 存疑（P2）：0 / 观感（P3）：0

## P0 违约

## P1 待签

## P2 存疑

## P3 观感

## 已杀清单

### K-1 假想行动者

- 死因：D
- 死因说明：命中 D 型。

## 自检记录

示例自检。

## 核验区

示例。
"""

// ---------------------------------------------------------------------------
// 纯单测：解析器与指纹行为。
// 每个测试都只断言一件事；失败信息带出实际值，便于定位文法漂移。
//
// 断言风格：
//   - Expect.equal：精确值比较，用于计数、枚举；
//   - Expect.isTrue / isNone / isSome：谓词，用于布尔条件；
//   - Expect.isEmpty：空列表，用于"零指纹"；
//   - failtestf：把实际值带进失败信息，避免"预期 X 实际 Y"没有 Y。
// ---------------------------------------------------------------------------

let parseTests =
    testList
        "Parse"
        [ // 空报告：零产出是合法产出，解析器不能因此报错。
          // 断言两件事：tally 全 0，且汇总行与计数一致。
          test "最小合法报告解析成功" {
              match Parse.parse minimalReport with
              | Ok r ->
                  Expect.equal (Report.tally r) (0, 0, 0, 0) "空报告计数为 0"
                  Expect.isTrue (Report.tallyMatchesSummary r) "汇总行与计数一致"
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // P1：三个必填字段（证据、依赖证据、建议注释）必须都进类型。
          // 这里只断言依赖证据有原文；"建议注释"目前不单独建模，
          // 解析器接受该字段但不强制（是否强制留给后续决定）。
          test "P1 条目解析成功且带依赖证据" {
              match Parse.parse p1Report with
              | Ok r ->
                  Expect.equal (Report.tally r) (0, 1, 0, 0) "P1 计数为 1"
                  match r.Findings with
                  | [ PendingSign(_, dep) ] -> Expect.isNonEmpty dep.ReliesOnUndeclared.Quote "依赖证据有原文"
                  | other -> failtestf "预期一个 PendingSign，实际：%A" other
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // P0 甲类矛盾：必须同时带契约证据、实现证据与"改哪边"。
          // 断言矛盾对的三个组成部分都在，且"改哪边"被解析为枚举。
          test "P0 甲类矛盾解析成功且带矛盾对" {
              match Parse.parse p0Report with
              | Ok r ->
                  Expect.equal (Report.tally r) (1, 0, 0, 0) "P0 计数为 1"
                  match r.Findings with
                  | [ Contradiction(_, pair) ] ->
                      Expect.equal pair.SideToFix Implementation "改哪边为 实现"
                      Expect.isNonEmpty pair.Contract.Quote "契约证据有原文"
                      Expect.isNonEmpty pair.Implementation.Quote "实现证据有原文"
                  | other -> failtestf "预期一个 Contradiction，实际：%A" other
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // P0 契约违反：验证草图里缺失的准入 b 有独立构造器。
          // 这条测试的存在本身是设计决策：契约违反不等于矛盾，需要独立举证形态。
          test "P0 契约违反解析成功" {
              match Parse.parse p0ContractReport with
              | Ok r ->
                  Expect.equal (Report.tally r) (1, 0, 0, 0) "P0 计数为 1"
                  match r.Findings with
                  | [ ContractViolation(_, _, side) ] ->
                      Expect.equal side Contract "改哪边为 契约"
                  | other -> failtestf "预期一个 ContractViolation，实际：%A" other
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // P0 缺防：验证 E 型放行的构造器。
          // 缺防不需要"改哪边"字段；它的修法是补防，因此字段表里没有这一项。
          test "P0 缺防解析成功" {
              match Parse.parse p0GuardReport with
              | Ok r ->
                  Expect.equal (Report.tally r) (1, 0, 0, 0) "P0 计数为 1"
                  match r.Findings with
                  | [ MissingGuard(_, src) ] -> Expect.isNonEmpty src.Quote "输入源证据有原文"
                  | other -> failtestf "预期一个 MissingGuard，实际：%A" other
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // P2/P3：验证"问题"与"机制"字段。
          // P2 必须有具体问题；P3 只陈述机制，不要求行动者。
          test "P2 与 P3 解析成功" {
              match Parse.parse p2p3Report with
              | Ok r ->
                  Expect.equal (Report.tally r) (0, 0, 1, 1) "P2=1, P3=1"
                  match r.Findings with
                  | [ InDoubt(_, q); Impression(_, m) ] ->
                      Expect.isNonEmpty q.Text "P2 有问题"
                      Expect.isNonEmpty m.Text "P3 有机制"
                  | other -> failtestf "预期 InDoubt + Impression，实际：%A" other
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // 已杀清单：F3 与图鉴 D 型都要能解析。
          // 验证死因载荷（原因文本）没有在解析中丢失。
          test "已杀条目解析成功" {
              match Parse.parse killedReport with
              | Ok r ->
                  Expect.equal (List.length r.Killed) 2 "两条已杀"
                  match r.Killed with
                  | [ { Cause = FailF3 _ }; { Cause = Archetype(D, _) } ] -> ()
                  | other -> failtestf "死因解析不符：%A" other
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // 自检为空：解析失败（对应 NonEmptyString，不靠指纹兜底）。
          // 这是"空自检构造不出来"的落点：失败发生在解析阶段，不是事后再检查。
          test "缺少自检记录正文解析失败" {
              match Parse.parse emptySelfCheckReport with
              | Ok _ -> failtest "预期解析失败（自检为空）"
              | Error es ->
                  Expect.isTrue (es |> List.exists (fun e -> e.Message.Contains "自检")) "错误提到自检"
          }

          // 缺章节：8 个顶层章节缺一即失败。
          // 章节标题是报告作为"接口"的一部分，缺节意味着下游无法定位条目。
          test "缺少顶层章节解析失败" {
              match Parse.parse missingSectionReport with
              | Ok _ -> failtest "预期解析失败（缺章节）"
              | Error es ->
                  Expect.isTrue (es |> List.exists (fun e -> e.Message.Contains "缺少章节")) "错误提到缺章节"
          }

          // NonEmptyString 的构造器：空串/空白串都返回 None。
          // 这是类型层"非法状态不可表示"的最小验证。
          test "NonEmptyString 拒绝空白" {
              Expect.isNone (NonEmptyString.create "") "空串被拒绝"
              Expect.isNone (NonEmptyString.create "   \n ") "空白串被拒绝"
              Expect.isSome (NonEmptyString.create "x") "非空串可构造"
          }

          // FP-4：汇总行与条目数不一致必须被指纹检出。
          // 之所以单独存 SummaryLine 而不是把 Tally 放进 Report：
          // 字段与条目数可能不一致，那是非法状态；这里让它成为可检出的错误。
          test "汇总行与条目数不一致命中 FP-4" {
              match Parse.parse tallyMismatchReport with
              | Ok r ->
                  Expect.isTrue (Fingerprints.check r |> List.contains TallyMismatch) "应命中 FP-4"
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // FP-2：图鉴处决没写"放行条件"必须被检出。
          // 对应设计文档附录 A.2：只写"命中 X 型"视为表演处决。
          test "图鉴处决未写放行条件核查命中 FP-2" {
              match Parse.parse archetypeNoRefutationReport with
              | Ok r ->
                  Expect.isTrue
                      (Fingerprints.check r |> List.contains ArchetypeWithoutRefutation)
                      "应命中 FP-2"
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          // 全部合法样例必须零指纹（结构断言单次即可，不涉及非确定性）。
          // 这条是回归护栏：新增指纹时如果误伤合法报告，这里会先红。
          // 合法样例覆盖：空报告、P1、P0 三种准入、P2/P3、已杀清单。
          // 注意：这里不包含 tallyMismatchReport / archetypeNoRefutationReport，
          // 因为它们故意带指纹，属于"必须被检出"的样例。
          test "合法样例零指纹" {
              for text in [ minimalReport; p1Report; p0Report; p0ContractReport; p0GuardReport; p2p3Report; killedReport ] do
                  match Parse.parse text with
                  | Ok r -> Expect.isEmpty (Fingerprints.check r) "合法样例应零指纹"
                  | Error es -> failtestf "合法样例解析失败：%A" es
          }
          ]

// ---------------------------------------------------------------------------
// FsCheck 性质：解析器要么干净失败，要么产出满足结构不变量的 Report。
// 用随机字符串当输入，验证不抛异常、不产生非法状态。
// 这是设计文档 §7.4 "拿被测对象自己的呓语当 fuzzer" 的落点。
//
// 为什么只有两条性质：
//   结构不变量能表达的只有这两条最硬的：
//     1) 不抛异常（解析器的失败必须走 Result）；
//     2) 解析成功时，tally 与汇总一致或被 FP-4 检出（不允许静默不一致）。
//   其余语义不变量（P0 必须有矛盾对等）已经由类型系统保证，
//   不需要在性质测试里重复验证。
// ---------------------------------------------------------------------------

let properties =
    testList
        "Properties"
        [ // 任意字符串都不应让解析器抛异常；失败必须走 Result.Error。
          // 解析器内部只用 Result 表达失败，不用异常；这里验证该约定。
          testProperty "解析器不抛异常" (fun (s: string) ->
              try
                  Parse.parse s |> ignore
                  true
              with _ -> false)

          // 解析成功时，tally 要么与汇总一致，要么被 FP-4 明确检出。
          // 不变量：Report 不允许出现"计数不一致却零指纹"的非法状态。
          // 这是把输出文法的不变量做成可被 fuzzer 检验的性质。
          // 反事实：如果没有 FP-4，这条性质就会失败——
          // 所以 FP-4 不是锦上添花，而是这条不变量的守门员。
          testProperty "解析成功时 tally 与条目数一致或可被 FP-4 检出" (fun (s: string) ->
              match Parse.parse s with
              | Ok r ->
                  Report.tallyMatchesSummary r || (Fingerprints.check r |> List.contains TallyMismatch)
              | Error _ -> true)
          ]

// ---------------------------------------------------------------------------
// 集成测试：读取 artifacts/*.md，解析并检查指纹。
// artifacts/ 不存在或为空时失败并提示（不静默跳过，避免假绿）。
//
// 为什么 F# 要读 artifacts 而不是自己调 LLM：
//   设计文档 §3 的边界是"Py 管非确定性，F# 管语法"。
//   F# 侧必须是纯的、可离线重复的；LLM 调用、重试、多数决都留在 Py 侧。
//   这样 F# 测试失败时，问题一定在语法/规则，而不是模型抖动。
// ---------------------------------------------------------------------------

/// 找到仓库根目录（SKILL.md 所在目录）；从当前目录向上查找。
/// 用 SKILL.md 作为标记而不是 .git：测试可能在打包后的目录里运行。
let repoRoot =
    let rec up (dir: System.IO.DirectoryInfo) =
        if System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "SKILL.md")) then dir
        elif isNull dir.Parent then dir
        else up dir.Parent
    up (System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory()))

/// artifacts 目录的绝对路径。
/// 放在仓库根的 artifacts/ 下，与 py_glue/dump_outputs.py 的默认输出一致。
let artifactsDir = System.IO.Path.Combine(repoRoot.FullName, "artifacts")

/// 列出 artifacts 下的全部报告文件。
/// 返回空列表时由测试报错，而不是在这里抛异常——让失败信息更明确。
let artifactFiles () =
    if System.IO.Directory.Exists artifactsDir then
        System.IO.Directory.GetFiles(artifactsDir, "*.md") |> Array.toList
    else
        []

let integrationTests =
    testList
        "Artifacts"
        [ // 没有 artifacts 就没有可验证的报告；失败而不是跳过，避免 CI 假绿。
          // 跳过会让"没跑过"看起来像"跑过了"。
          test "artifacts 存在且非空" {
              let files = artifactFiles ()
              if List.isEmpty files then
                  failtestf "artifacts/ 中没有报告；请先运行 python py_glue/dump_outputs.py（目录：%s）" artifactsDir
          }

          // 每份报告都必须按 output.md 文法解析成功，且零指纹。
          // 解析失败或指纹非空都收集到 bad 里一次性报出，避免逐个修复。
          test "所有 artifact 报告均可解析且零指纹" {
              let files = artifactFiles ()
              if List.isEmpty files then
                  failtestf "artifacts/ 中没有报告；请先运行 python py_glue/dump_outputs.py（目录：%s）" artifactsDir
              else
                  let bad = ResizeArray<string>()
                  for f in files do
                      let text = System.IO.File.ReadAllText f
                      match Parse.parse text with
                      | Error es ->
                          bad.Add(System.IO.Path.GetFileName f + " 解析失败：" + (es |> List.map (fun e -> e.Message) |> String.concat "; "))
                      | Ok r ->
                          let fps = Fingerprints.check r
                          if not (List.isEmpty fps) then
                              bad.Add(
                                  System.IO.Path.GetFileName f
                                  + " 命中指纹："
                                  + (fps |> List.map Fingerprints.name |> String.concat ", ")
                              )
                  Expect.isEmpty (List.ofSeq bad) (String.concat "\n" (List.ofSeq bad))
          }
          ]

/// 入口：Expecto 按参数运行测试；退出码即测试结果（0 = 全通过）。
///
/// 为什么用 Expecto 而不是 dotnet test：
///   Expecto 是可执行测试框架，dotnet run 就能跑；不需要测试适配器。
///   当前阶段不接 VSTest，保持依赖最少。
[<EntryPoint>]
let main argv =
    // 顺序运行：避免多个测试同时读写控制台输出，日志更可读。
    // 同时解析器与指纹检查都是纯函数，顺序运行不会损失覆盖。
    let config = { defaultConfig with runInParallel = false }
    runTestsWithCLIArgs [] argv (testList "harness" [ parseTests; properties; integrationTests ])
