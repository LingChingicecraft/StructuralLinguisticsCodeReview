// Parse.fs —— 严格文法解析器：references/output.md 的直接翻译。
//
// 输入：报告全文（string）。
// 输出：Result<Report, ParseError list>。任何结构缺失都返回 Error，不抛异常。
//
// 设计要点：
//   - 8 个固定章节标题（顺序固定），缺一即解析失败；
//   - 汇总行固定格式，P0–P3 计数必填；
//   - 条目以 `### <编号> <标题>` 开始，字段为 `- <字段名>：<值>`；
//   - 字段名用全角冒号 `：` 分隔（与 output.md 一致）；
//   - 自检记录非空，空节即失败（对应 NonEmptyString）。

namespace Harness

/// 解析错误：行号 + 说明。解析器只返回 Error，不抛异常。
type ParseError = { Line: int; Message: string }

module Parse =

    // ---------------------------------------------------------------------
    // 基础工具：纯字符串处理，不依赖正则库的语义差异。
    // ---------------------------------------------------------------------

    /// 把文本按行拆开，保留 1 起始行号。
    let private lines (text: string) : (int * string) list =
        text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n')
        |> Array.mapi (fun i l -> (i + 1, l))
        |> Array.toList

    /// 顶层章节标题行的识别（`## 分级汇总` 等）。
    let private isSectionHeading (title: string) (line: string) : bool =
        line.Trim() = "## " + title

    /// 条目标题行的识别（`### P0-1 标题`）：返回编号与标题。
    let private parseHeading (line: string) : (string * string) option =
        let t = line.Trim()
        if t.StartsWith("### ") then
            let rest = t.Substring(4).Trim()
            let parts = rest.Split([| ' ' |], 2, System.StringSplitOptions.RemoveEmptyEntries)
            if parts.Length = 2 then Some(parts.[0], parts.[1])
            elif parts.Length = 1 then Some(parts.[0], "")
            else None
        else
            None

    /// 字段行（`- 字段名：值`）的识别：返回字段名与值。
    let private parseField (line: string) : (string * string) option =
        let t = line.Trim()
        if t.StartsWith("- ") then
            let rest = t.Substring(2).Trim()
            let idx = rest.IndexOf('：')
            if idx > 0 then
                Some(rest.Substring(0, idx).Trim(), rest.Substring(idx + 1).Trim())
            else
                None
        else
            None

    /// 汇总行：`必改（P0）：N / 待签（P1）：N / 存疑（P2）：N / 观感（P3）：N`。
    /// 去掉 Markdown 加粗标记后匹配；格式不符返回 None。
    let private parseSummaryLine (line: string) : SummaryLine option =
        let t = line.Trim().Replace("*", "").Trim()
        let m =
            System.Text.RegularExpressions.Regex.Match(
                t,
                @"^必改（P0）：(\d+)\s*/\s*待签（P1）：(\d+)\s*/\s*存疑（P2）：(\d+)\s*/\s*观感（P3）：(\d+)$"
            )
        if m.Success then
            Some
                { P0 = int m.Groups.[1].Value
                  P1 = int m.Groups.[2].Value
                  P2 = int m.Groups.[3].Value
                  P3 = int m.Groups.[4].Value }
        else
            None

    // ---------------------------------------------------------------------
    // 章节切片：返回每个顶层章节的正文行（不含标题行）。
    // ---------------------------------------------------------------------

    /// 取某个章节标题之后的正文行，直到下一个 `## ` 标题或文件结束。
    let private sectionLines (title: string) (all: (int * string) list) : (int * string) list =
        // 先定位标题行，再顺序收集，直到下一个顶层标题。
        let idx = all |> List.tryFindIndex (fun (_, l) -> isSectionHeading title l)
        match idx with
        | None -> []
        | Some i ->
            let rec collect (acc: (int * string) list) (rest: (int * string) list) : (int * string) list =
                match rest with
                | [] -> List.rev acc
                | (ln, l) :: tail ->
                    if l.Trim().StartsWith("## ") then List.rev acc
                    else collect ((ln, l) :: acc) tail
            collect [] (List.skip (i + 1) all)

    /// 取字段值；缺失或空值返回 None。
    let private field (name: string) (fields: (string * string) list) : string option =
        fields
        |> List.tryFind (fun (n, _) -> n = name)
        |> Option.bind (fun (_, v) -> if System.String.IsNullOrWhiteSpace v then None else Some v)

    /// 从字段取 Evidence；Quote 至少要有内容。
    let private evidenceFrom (fields: (string * string) list) (name: string) : Evidence option =
        field name fields
        |> Option.map (fun v -> { File = ""; Location = ""; Quote = v })

    /// 解析改哪边。
    let private parseFixSide (v: string) : FixSide option =
        match v.Trim() with
        | "实现" -> Some Implementation
        | "契约" -> Some Contract
        | "都改" -> Some Both
        | _ -> None

    /// 把章节正文切成块：每个 `### ` 行开始一个新块，块内收集字段与说明行。
    /// 返回 (行号, 标题, 字段列表, 说明正文) 列表。
    let private splitBlocks (section: (int * string) list) : (int * string * (string * string) list * string) list =
        let blocks = ResizeArray<int * string * ResizeArray<string * string> * ResizeArray<string>>()
        let mutable current: (int * string * ResizeArray<string * string> * ResizeArray<string>) option = None
        for (ln, l) in section do
            match parseHeading l with
            | Some(h, title) ->
                // 新块开始：先把上一个块收尾。
                match current with
                | Some(ln0, t0, fs, body) ->
                    blocks.Add(ln0, t0, fs, body)
                    current <- Some(ln, h + " " + title, ResizeArray(), ResizeArray())
                | None ->
                    current <- Some(ln, h + " " + title, ResizeArray(), ResizeArray())
            | None ->
                match current with
                | Some(ln0, t0, fs, body) ->
                    match parseField l with
                    | Some f -> fs.Add f
                    | None -> body.Add l
                | None -> () // 条目之前的说明文字，忽略
        match current with
        | Some(ln0, t0, fs, body) -> blocks.Add(ln0, t0, fs, body)
        | None -> ()
        blocks
        |> Seq.map (fun (ln, t, fs, body) -> (ln, t, List.ofSeq fs, String.concat "\n" (Seq.toList body)))
        |> List.ofSeq

    /// 解析一个 P0 条目（按 `类型` 字段分派到三种 P0 构造器）。
    let private parseP0 (ln: int) (fields: (string * string) list) : Result<Finding, ParseError> =
        let fail msg = Error { Line = ln; Message = msg }
        match field "类型" fields with
        | Some "甲类矛盾" ->
            match evidenceFrom fields "契约证据", evidenceFrom fields "实现证据", field "改哪边" fields |> Option.bind parseFixSide with
            | Some c, Some i, Some side ->
                let base' = evidenceFrom fields "证据" |> Option.defaultValue c
                Ok(Contradiction(base', { Contract = c; Implementation = i; SideToFix = side }))
            | _ -> fail "P0 甲类矛盾缺少 契约证据/实现证据/改哪边"
        | Some "契约违反" ->
            match evidenceFrom fields "契约证据", evidenceFrom fields "违约证据", field "改哪边" fields |> Option.bind parseFixSide with
            | Some c, Some v, Some side -> Ok(ContractViolation(c, v, side))
            | _ -> fail "P0 契约违反缺少 契约证据/违约证据/改哪边"
        | Some "缺防" ->
            match evidenceFrom fields "证据", evidenceFrom fields "输入源证据" with
            | Some e, Some src -> Ok(MissingGuard(e, src))
            | _ -> fail "P0 缺防缺少 证据/输入源证据"
        | Some other -> fail ("未知 P0 类型：" + other)
        | None -> fail "P0 条目缺少 类型 字段"

    /// 解析 P1 条目。
    let private parseP1 (ln: int) (fields: (string * string) list) : Result<Finding, ParseError> =
        match evidenceFrom fields "证据", evidenceFrom fields "依赖证据" with
        | Some e, Some dep -> Ok(PendingSign(e, { ReliesOnUndeclared = dep }))
        | _ -> Error { Line = ln; Message = "P1 缺少 证据/依赖证据" }

    /// 解析 P2 条目。
    let private parseP2 (ln: int) (fields: (string * string) list) : Result<Finding, ParseError> =
        match evidenceFrom fields "证据", field "问题" fields with
        | Some e, Some q -> Ok(InDoubt(e, { Text = q }))
        | _ -> Error { Line = ln; Message = "P2 缺少 证据/问题" }

    /// 解析 P3 条目。
    let private parseP3 (ln: int) (fields: (string * string) list) : Result<Finding, ParseError> =
        match evidenceFrom fields "证据", field "机制" fields with
        | Some e, Some m -> Ok(Impression(e, { Text = m }))
        | _ -> Error { Line = ln; Message = "P3 缺少 证据/机制" }

    /// 解析已杀条目（`### K-<序号> <候选>`）。
    let private parseKilled (ln: int) (title: string) (fields: (string * string) list) : Result<Killed, ParseError> =
        let candidate =
            match title.Split([| ' ' |], 2, System.StringSplitOptions.RemoveEmptyEntries) with
            | [| _; rest |] -> rest
            | _ -> title
        match field "死因" fields, field "死因说明" fields with
        | Some cause, Some reason ->
            let cause' =
                match cause.Trim() with
                | "F1" -> Ok(FailF1 reason)
                | "F2" -> Ok(FailF2 reason)
                | "F3" -> Ok(FailF3 reason)
                | x when x.Length = 1 && "ABCDEFG".Contains(x) ->
                    let at =
                        match x with
                        | "A" -> A | "B" -> B | "C" -> C | "D" -> D | "E" -> E | "F" -> F | _ -> G
                    Ok(Archetype(at, { Reasoning = reason }))
                | other -> Error { Line = ln; Message = "未知死因：" + other }
            match cause' with
            | Ok c -> Ok { Candidate = candidate; Cause = c }
            | Error e -> Error e
        | _ -> Error { Line = ln; Message = "已杀条目缺少 死因/死因说明" }

    /// 解析一个章节里的所有条目。
    let private parseBlocks (section: (int * string) list) (parseOne: int -> string -> (string * string) list -> Result<'a, ParseError>) : 'a list * ParseError list =
        let rs = splitBlocks section |> List.map (fun (ln, title, fields, _) -> parseOne ln title fields)
        let oks = rs |> List.choose (function Ok x -> Some x | Error _ -> None)
        let errs = rs |> List.choose (function Error e -> Some e | Ok _ -> None)
        (oks, errs)

    /// 主入口：解析整份报告。
    let parse (text: string) : Result<Report, ParseError list> =
        let all = lines text
        let sectionTitles =
            [ "分级汇总"; "P0 违约"; "P1 待签"; "P2 存疑"; "P3 观感"; "已杀清单"; "自检记录"; "核验区" ]
        let missing =
            sectionTitles
            |> List.filter (fun t -> sectionLines t all |> List.isEmpty)
        // 注意：章节存在但正文为空是合法的（如 P2 写"无"）；这里用标题是否存在判断。
        let missingTitles =
            sectionTitles
            |> List.filter (fun t -> all |> List.exists (fun (_, l) -> isSectionHeading t l) |> not)
        if not (List.isEmpty missingTitles) then
            Error [ { Line = 0; Message = "缺少章节：" + String.concat "、" missingTitles } ]
        else
            let errors = ResizeArray<ParseError>()
            // 汇总行：分级汇总章节内第一个能匹配的行。
            let summaryOpt =
                sectionLines "分级汇总" all
                |> List.tryPick (fun (ln, l) -> parseSummaryLine l |> Option.map (fun s -> (ln, s)))
            match summaryOpt with
            | None -> errors.Add { Line = 0; Message = "分级汇总章节缺少汇总行" }
            | Some _ -> ()
            // 各等级条目。
            let p0s, e0 = parseBlocks (sectionLines "P0 违约" all) (fun ln _ f -> parseP0 ln f)
            let p1s, e1 = parseBlocks (sectionLines "P1 待签" all) (fun ln _ f -> parseP1 ln f)
            let p2s, e2 = parseBlocks (sectionLines "P2 存疑" all) (fun ln _ f -> parseP2 ln f)
            let p3s, e3 = parseBlocks (sectionLines "P3 观感" all) (fun ln _ f -> parseP3 ln f)
            let kills, ek = parseBlocks (sectionLines "已杀清单" all) (fun ln t f -> parseKilled ln t f)
            for e in e0 do errors.Add e
            for e in e1 do errors.Add e
            for e in e2 do errors.Add e
            for e in e3 do errors.Add e
            for e in ek do errors.Add e
            // 自检记录：正文非空。
            let selfCheckText =
                sectionLines "自检记录" all
                |> List.map snd
                |> List.filter (fun l -> not (System.String.IsNullOrWhiteSpace l))
                |> String.concat "\n"
            let selfCheck =
                match NonEmptyString.create selfCheckText with
                | Some sc -> sc
                | None ->
                    errors.Add { Line = 0; Message = "自检记录为空" }
                    NonEmptyString.create "占位" |> Option.get
            let verification =
                sectionLines "核验区" all |> List.map snd |> String.concat "\n"
            if errors.Count > 0 then
                Error(List.ofSeq errors)
            else
                let findings = p0s @ p1s @ p2s @ p3s
                let summary' = summaryOpt |> Option.get |> snd
                Ok
                    { Summary = summary'
                      Findings = findings
                      Killed = kills
                      SelfCheck = selfCheck
                      Verification = verification }
