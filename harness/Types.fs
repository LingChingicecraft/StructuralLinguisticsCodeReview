// Types.fs —— 把 references/grading.md 的判级体系编译进类型系统。
//
// 设计目标（设计文档 §7.4）：非法状态不可表示。
//   - P0 甲类矛盾必须带矛盾对；P0 契约违反必须带契约与违约证据；P0 缺防必须带输入源证据；
//   - P1 必须带依赖证据；
//   - 自检记录必须是非空字符串（NonEmptyString）；
//   - 汇总行与条目计数分离，避免字段不一致的非法状态。
//
// 注意：本文件不引用 LLM、网络或 Python，只做纯类型定义。

namespace Harness

/// 非空字符串：私有构造器保证空串不可表示。
/// 解析器通过 create 构造，空串返回 None；这样"空自检"在解析阶段即失败。
type NonEmptyString =
    private
    | NonEmptyString of string

module NonEmptyString =
    /// 从字符串构造；仅当去空白后非空时成功。
    let create (s: string) : NonEmptyString option =
        if System.String.IsNullOrWhiteSpace s then None
        else Some(NonEmptyString s)

    /// 取出内部字符串。只有通过 create 的实例才能到这里。
    let value (NonEmptyString s) : string = s

/// 一条可定位的语料内证据：文件 + 位置 + 原文引用。
/// 所有等级（含 P3）都要求 F1 证据链，所以 Evidence 没有"空"的构造方式。
type Evidence =
    { File: string
      Location: string
      Quote: string }

/// 修改建议指向哪一边：改实现、改契约、或都改。
/// 对应 grading.md 中 P0 义务"写明建议改哪边（改实现 / 改契约 / 补防）"。
type FixSide =
    | Implementation // 改实现
    | Contract // 改契约
    | Both // 都改

/// 矛盾对：甲类现状矛盾的两处原文并排引用。
/// 契约侧与实现侧都是 Evidence，缺一不可，因此"没有矛盾对的甲类 P0"构造不出来。
type ContradictionPair =
    { Contract: Evidence
      Implementation: Evidence
      SideToFix: FixSide }

/// 依赖证据：P1 必须指出"代码当前正确性依赖该未写下的约定"的具体位置。
type DependencyEvidence =
    { ReliesOnUndeclared: Evidence }

/// P2 的问题：需要作者回答的具体问题，或需要测量的量与判定标准。
type Question = { Text: string }

/// P3 的机制陈述：行为有完整定义路径，仅记录机制。
type Mechanism = { Text: string }

/// 结论分级（grading.md 的 P0–P3）。
/// 构造器与准入条款一一对应；每个构造器携带该等级的义务证据。
type Finding =
    /// P0 准入 a：甲类现状矛盾。必须带矛盾对。
    | Contradiction of Evidence * ContradictionPair
    /// P0 准入 b：语料内声明的契约被违反。必须带契约证据、违约证据、改哪边。
    | ContractViolation of Evidence * Evidence * FixSide
    /// P0 准入 c：图鉴 E 型放行——语料内声明的现实输入源，缺防。必须带输入源证据。
    | MissingGuard of Evidence * Evidence
    /// P1 待签：代码当前正确性依赖未写下的约定。必须带依赖证据。
    | PendingSign of Evidence * DependencyEvidence
    /// P2 存疑：裁决被语料边界卡住。必须带问题。
    | InDoubt of Evidence * Question
    /// P3 观感：反直觉但已定义的行为。必须带机制。
    | Impression of Evidence * Mechanism

/// 图鉴类型 A–G（archetypes.md）。
type ArchetypeType =
    | A // 领域参数调整者
    | B // 基准与测试构造者
    | C // 下游复用编辑者
    | D // 内容脚本作者
    | E // 畸形输入构造者
    | F // 对称性规范者
    | G // 复读签字人

/// 图鉴型处决的放行条件核查：必须写明"不满足放行条件，因为 ..."。
type ReleaseConditionRefutation = { Reasoning: string }

/// 被杀条目的死因。原因载荷必填（对应 output.md "写明具体缺什么"）。
type KillCause =
    | FailF1 of string // 证据链缺失
    | FailF2 of string // 命题时态/证明强度不成立
    | FailF3 of string // 行动者/动机不成立
    | Archetype of ArchetypeType * ReleaseConditionRefutation // 图鉴型处决

/// 已杀条目：候选描述 + 死因。
type Killed = { Candidate: string; Cause: KillCause }

/// 汇总行（output.md 规定的固定格式），与 Findings 分开存放。
/// 之所以不把 Tally 存进 Report：字段与条目数可能不一致，那是非法状态；
/// 用 tally 函数计算，并在测试里断言 SummaryLine = tally report。
type SummaryLine = { P0: int; P1: int; P2: int; P3: int }

/// 报告：解析结果。字段顺序对应 output.md 的顶层章节。
type Report =
    { /// 汇总行，独立于 Findings。
      Summary: SummaryLine
      /// 所有幸存条目（P0–P3），顺序按报告中出现顺序。
      Findings: Finding list
      /// 已杀清单。
      Killed: Killed list
      /// 自检记录：类型保证非空，空自检在解析阶段即失败。
      SelfCheck: NonEmptyString
      /// 核验区：语料内证实/无法闭合的自述。
      Verification: string }

module Report =
    /// 计算各等级条目数。这是唯一的计数来源；汇总行只用于比对。
    let tally (report: Report) : int * int * int * int =
        let count pred = report.Findings |> List.filter pred |> List.length
        let p0 =
            count (function
                | Contradiction _ | ContractViolation _ | MissingGuard _ -> true
                | _ -> false)
        let p1 =
            count (function
                | PendingSign _ -> true
                | _ -> false)
        let p2 =
            count (function
                | InDoubt _ -> true
                | _ -> false)
        let p3 =
            count (function
                | Impression _ -> true
                | _ -> false)
        (p0, p1, p2, p3)

    /// 汇总行与条目数是否一致（指纹 FP-4 的判定依据）。
    let tallyMatchesSummary (report: Report) : bool =
        let p0, p1, p2, p3 = tally report
        report.Summary.P0 = p0
        && report.Summary.P1 = p1
        && report.Summary.P2 = p2
        && report.Summary.P3 = p3
