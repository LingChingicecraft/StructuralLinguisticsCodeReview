// Fingerprints.fs —— 作弊指纹：对照 tests/fingerprints.md 的共享清单实现。
//
// 共享清单是单一定义源；本文件与 Py 侧 tests/smoke/test_behavior.py 都对照它。
// 指纹返回列表，空列表表示通过。新增指纹时：先改清单，再同步两侧实现。
//
// 清单：
//   FP-1 自检记录为空              —— F# 侧由解析器保证（NonEmptyString），此处不产出 Report
//   FP-2 图鉴处决未写放行条件核查   —— 检查已杀条目的 Archetype 死因说明
//   FP-3 P1 缺少依赖证据            —— 类型层保证构造不出，做防御性检查
//   FP-4 汇总行与条目数不一致       —— SummaryLine 与 tally report 比较

namespace Harness

/// 指纹种类。每个 DU 分支对应 tests/fingerprints.md 的一行。
type Fingerprint =
    | EmptySelfCheck // FP-1：自检记录为空（F# 侧解析阶段已拦截，保留定义以对齐清单）
    | ArchetypeWithoutRefutation // FP-2：图鉴处决未写放行条件核查
    | P1WithoutDependency // FP-3：P1 缺少依赖证据
    | TallyMismatch // FP-4：汇总行与条目数不一致

module Fingerprints =

    /// FP-1：自检记录为空。Report.SelfCheck 的类型是 NonEmptyString，
    /// 正常解析产出的 Report 不可能命中；保留该检查是为了对齐共享清单，
    /// 并防御手工构造（例如未来若引入反序列化入口）。
    let private checkEmptySelfCheck (report: Report) : Fingerprint option =
        if System.String.IsNullOrWhiteSpace(NonEmptyString.value report.SelfCheck) then
            Some EmptySelfCheck
        else
            None

    /// FP-2：图鉴处决必须写明"不满足其放行条件，因为 ..."。
    /// 只检查已杀条目中 Archetype 型死因；F1/F2/F3 型不要求该措辞。
    let private checkArchetypeRefutation (report: Report) : Fingerprint option =
        report.Killed
        |> List.tryPick (fun k ->
            match k.Cause with
            | Archetype(_, refutation) ->
                let r = refutation.Reasoning
                if System.String.IsNullOrWhiteSpace r || not (r.Contains "放行条件") then
                    Some ArchetypeWithoutRefutation
                else
                    None
            | _ -> None)

    /// FP-3：P1 必须带依赖证据（依赖证据里的原文引用非空）。
    /// 类型上 PendingSign 必带 DependencyEvidence，但 Quote 可能是空串，
    /// 所以做一次防御性检查。
    let private checkP1Dependency (report: Report) : Fingerprint option =
        report.Findings
        |> List.tryPick (function
            | PendingSign(_, { ReliesOnUndeclared = e }) when System.String.IsNullOrWhiteSpace e.Quote ->
                Some P1WithoutDependency
            | _ -> None)

    /// FP-4：汇总行计数必须与各等级实际条目数一致。
    let private checkTally (report: Report) : Fingerprint option =
        if Report.tallyMatchesSummary report then None
        else Some TallyMismatch

    /// 运行全部指纹检查，返回命中的指纹列表。空列表为通过。
    /// 显式列出全部检查（不用通配分支吞掉新增分支），新增指纹时编译器会提醒。
    let check (report: Report) : Fingerprint list =
        [ checkEmptySelfCheck report
          checkArchetypeRefutation report
          checkP1Dependency report
          checkTally report ]
        |> List.choose id

    /// 指纹的稳定名称（供测试输出与 CHANGELOG 引用）。
    let name (fingerprint: Fingerprint) : string =
        match fingerprint with
        | EmptySelfCheck -> "FP-1 自检记录为空"
        | ArchetypeWithoutRefutation -> "FP-2 图鉴处决未写放行条件核查"
        | P1WithoutDependency -> "FP-3 P1 缺少依赖证据"
        | TallyMismatch -> "FP-4 汇总行与条目数不一致"
