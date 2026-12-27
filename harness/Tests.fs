// Tests.fs —— Expecto 测试入口：纯单测 + 读 artifacts 的集成测试 + FsCheck 性质。
//
// 边界：本文件不调用 LLM、不发起网络请求。集成测试只读取 artifacts/ 里
// 已经由 py_glue/dump_outputs.py 落盘的报告文本。
//
// 运行：dotnet run --project harness

module Tests

open Expecto
open Harness

// ---------------------------------------------------------------------------
// 测试样例：最小合法报告文本（按 references/output.md 的硬性文法手写）。
// 用 triple-quoted 字符串，避免缩进干扰。
// ---------------------------------------------------------------------------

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

/// 缺少自检记录正文的报告：应解析失败（FP-1 由解析器拦截）。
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

/// 缺少 P2 章节的报告：应解析失败。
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
// 纯单测：解析器行为。
// ---------------------------------------------------------------------------

let parseTests =
    testList
        "Parse"
        [ test "最小合法报告解析成功" {
              match Parse.parse minimalReport with
              | Ok r ->
                  Expect.equal (Report.tally r) (0, 0, 0, 0) "空报告计数为 0"
                  Expect.isTrue (Report.tallyMatchesSummary r) "汇总行与计数一致"
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          test "P1 条目解析成功且带依赖证据" {
              match Parse.parse p1Report with
              | Ok r ->
                  Expect.equal (Report.tally r) (0, 1, 0, 0) "P1 计数为 1"
                  match r.Findings with
                  | [ PendingSign(_, dep) ] -> Expect.isNonEmpty dep.ReliesOnUndeclared.Quote "依赖证据有原文"
                  | other -> failtestf "预期一个 PendingSign，实际：%A" other
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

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

          test "缺少自检记录正文解析失败" {
              match Parse.parse emptySelfCheckReport with
              | Ok _ -> failtest "预期解析失败（自检为空）"
              | Error es ->
                  Expect.isTrue (es |> List.exists (fun e -> e.Message.Contains "自检")) "错误提到自检"
          }

          test "缺少顶层章节解析失败" {
              match Parse.parse missingSectionReport with
              | Ok _ -> failtest "预期解析失败（缺章节）"
              | Error es ->
                  Expect.isTrue (es |> List.exists (fun e -> e.Message.Contains "缺少章节")) "错误提到缺章节"
          }

          test "汇总行与条目数不一致命中 FP-4" {
              match Parse.parse tallyMismatchReport with
              | Ok r ->
                  Expect.isTrue (Fingerprints.check r |> List.contains TallyMismatch) "应命中 FP-4"
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }

          test "图鉴处决未写放行条件核查命中 FP-2" {
              match Parse.parse archetypeNoRefutationReport with
              | Ok r ->
                  Expect.isTrue
                      (Fingerprints.check r |> List.contains ArchetypeWithoutRefutation)
                      "应命中 FP-2"
              | Error es -> failtestf "预期解析成功，实际错误：%A" es
          }
          ]

// ---------------------------------------------------------------------------
// FsCheck 性质：解析器要么干净失败，要么产出满足结构不变量的 Report。
// 用随机字符串当输入，验证不抛异常、不产生非法状态。
// ---------------------------------------------------------------------------

let properties =
    testList
        "Properties"
        [ testProperty "解析器不抛异常" (fun (s: string) ->
              try
                  Parse.parse s |> ignore
                  true
              with _ -> false)

          testProperty "解析成功时 tally 与条目数一致或可被 FP-4 检出" (fun (s: string) ->
              match Parse.parse s with
              | Ok r ->
                  // 解析成功的报告必须满足：tally 与汇总一致，或者被 FP-4 明确检出。
                  Report.tallyMatchesSummary r || (Fingerprints.check r |> List.contains TallyMismatch)
              | Error _ -> true)
          ]

// ---------------------------------------------------------------------------
// 集成测试：读取 artifacts/*.md，解析并检查指纹。
// artifacts/ 不存在时失败并提示（不静默跳过，避免假绿）。
// ---------------------------------------------------------------------------

/// 找到仓库根目录（harness/ 的上一级）。
let repoRoot =
    let rec up (dir: System.IO.DirectoryInfo) =
        if System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "SKILL.md")) then dir
        elif isNull dir.Parent then dir
        else up dir.Parent
    up (System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory()))

let artifactsDir = System.IO.Path.Combine(repoRoot.FullName, "artifacts")

let artifactFiles () =
    if System.IO.Directory.Exists artifactsDir then
        System.IO.Directory.GetFiles(artifactsDir, "*.md") |> Array.toList
    else
        []

let integrationTests =
    testList
        "Artifacts"
        [ test "artifacts 存在且非空" {
              let files = artifactFiles ()
              if List.isEmpty files then
                  failtestf "artifacts/ 中没有报告；请先运行 python py_glue/dump_outputs.py（目录：%s）" artifactsDir
          }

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

[<EntryPoint>]
let main argv =
    let config = { defaultConfig with runInParallel = false }
    runTestsWithCLIArgs [] argv (testList "harness" [ parseTests; properties; integrationTests ])
