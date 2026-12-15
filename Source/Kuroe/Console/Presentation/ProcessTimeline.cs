using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>过程时间线的内容构建：执行详情按概要、输入取值、输出取值、执行器表现或 LLM 执行信息、
/// LLM 消息块、失败说明、过程记录的次序给出完整正文，只有概要默认展开，其余项默认折叠；
/// 任务过程记录页只给全部记录。正文不裁剪，展开与折叠由界面承担。</summary>
internal static class ProcessTimeline
{
    /// <summary>执行详情的一页时间线：只有概要默认展开，其余项默认折叠。</summary>
    /// <param name="task">执行所属的任务快照。</param>
    /// <param name="execution">执行快照。</param>
    /// <param name="now">取当前时刻以算未收口执行的耗时。</param>
    /// <param name="presentations">执行表现目录。</param>
    public static PageSegment.Timeline ForExecution(
        TaskSnapshot task,
        ExecutionSnapshot execution,
        DateTimeOffset now,
        ExecutionPresentationCatalog presentations)
    {
        ErrorOr<FlowPresentationSection> section = presentations.Section(execution);
        FlowInputPresentation presentation = section.IsError
            ? FlowInputPresentation.None
            : section.Value.InputPresentation;
        List<PageTimelineItem> items =
        [
            Summary(task, execution, now),
            PortInputs(execution),
            Outputs(execution),
            Executor(section),
        ];
        if ((presentation & FlowInputPresentation.Messages) != 0)
        {
            items.AddRange(MessageItems(execution));
        }

        if (execution.Failures.Count > 0)
        {
            items.Add(Failures(execution));
        }

        items.AddRange(Records(
            task,
            execution.Id,
            withExecution: false,
            emptyHint: execution.State.IsLive() ? "还没有记录。" : "没有过程记录。",
            emptyExpanded: false));

        return new PageSegment.Timeline(items)
        {
            Key = $"execution:{task.Id.Value}:{execution.Id.Value}:timeline",
        };
    }

    /// <summary>任务过程记录页的一页时间线，按发生顺序给出全部记录，没有记录时的提示项默认展开。</summary>
    /// <param name="task">任务快照。</param>
    public static PageSegment.Timeline ForTask(TaskSnapshot task)
    {
        IReadOnlyList<PageTimelineItem> records = Records(
            task,
            execution: null,
            withExecution: true,
            emptyHint: "还没有记录。",
            emptyExpanded: true);

        return new PageSegment.Timeline(records)
        {
            Key = $"task:{task.Id.Value}:timeline",
        };
    }

    /// <summary>概要项：通用执行信息，正文完整，默认展开。</summary>
    private static PageTimelineItem Summary(TaskSnapshot task, ExecutionSnapshot execution, DateTimeOffset now)
    {
        List<(string Label, string Value)> fields =
        [
            ("任务", $"{task.Id.Value} {task.Title}"),
            ("节点", execution.Request.Step.Value),
            ("轮次", $"第 {task.RoundOf(execution)} 轮"),
            ("状态", Labels.Of(execution.State)),
            ("活动", execution.State.IsLive() && execution.Progress.Length > 0 ? execution.Progress : "—"),
            ("开始", Labels.Clock(execution.StartedAt)),
            ("结束", Labels.Clock(execution.FinishedAt)),
            ("耗时", Labels.Elapsed((execution.FinishedAt ?? now) - (execution.StartedAt ?? execution.CreatedAt))),
        ];

        int width = fields.Max(field => field.Label.Length);
        List<string> lines =
        [
            .. fields.Select(field => $"{field.Label.PadRight(width)}  {field.Value}"),
        ];

        return new PageTimelineItem(
            "summary",
            "概要",
            string.Join('\n', lines),
            ToneTable.Of(execution.State),
            Tone.Normal,
            Expanded: true);
    }

    /// <summary>执行器表现项：表现段按字段、文本、表格与树的文本形态展开，正文完整，默认折叠。</summary>
    private static PageTimelineItem Executor(ErrorOr<FlowPresentationSection> section)
    {
        if (section.IsError)
        {
            return new PageTimelineItem(
                "executor",
                "执行器表现",
                string.Join('\n', section.ErrorsOrEmptyList.Select(error => error.Description)),
                Tone.Error,
                Tone.Error,
                Expanded: false);
        }

        return new PageTimelineItem(
            "executor",
            section.Value.Title,
            Flatten(section.Value),
            Tone.Normal,
            Tone.Normal,
            Expanded: false);
    }

    /// <summary>按端口分组的输入项：按输入给出端口、类型、来源、分段与完整内容，默认折叠。</summary>
    private static PageTimelineItem PortInputs(ExecutionSnapshot execution)
    {
        IReadOnlyList<ExecutionInputValue> inputs = execution.Request.Inputs;
        if (inputs.Count == 0)
        {
            return new PageTimelineItem(
                "inputs",
                "输入取值 0 条",
                "没有取到任何来源内容。",
                Tone.Hint,
                Tone.Hint,
                Expanded: false);
        }

        List<string> lines = [];
        for (int index = 0; index < inputs.Count; index++)
        {
            AppendInput(lines, execution, inputs[index], index);
            if (index < inputs.Count - 1)
            {
                lines.Add(string.Empty);
            }
        }

        return new PageTimelineItem(
            "inputs",
            $"输入取值 {inputs.Count} 条",
            string.Join('\n', lines),
            Tone.Normal,
            Tone.Normal,
            Expanded: false);
    }

    /// <summary>在公有输入分组之外追加实际消息：过滤空文本与信号输入，上下文输入排在普通输入之前，消息项默认折叠。</summary>
    private static List<PageTimelineItem> MessageItems(ExecutionSnapshot execution)
    {
        List<(int Index, ExecutionInputValue Value, ExecutionInputPort? Port)> messages = [];
        for (int index = 0; index < execution.Request.Inputs.Count; index++)
        {
            ExecutionInputValue input = execution.Request.Inputs[index];
            ExecutionInputPort? port = InputPort(execution, input.Port);
            if (port?.Kind == ExecutionPortKind.Signal || input.Text.Length == 0)
            {
                continue;
            }

            messages.Add((index, input, port));
        }

        List<(int Index, ExecutionInputValue Value, ExecutionInputPort? Port)> ordered =
        [
            .. messages
                .OrderBy(message => message.Port?.Kind == ExecutionPortKind.Context ? 0 : 1)
                .ThenBy(message => message.Index),
        ];
        Dictionary<string, int> totals = ordered
            .GroupBy(message => message.Value.Port.Value)
            .ToDictionary(group => group.Key, group => group.Count());
        Dictionary<string, int> seen = [];

        List<PageTimelineItem> items = [];
        foreach ((int index, ExecutionInputValue input, ExecutionInputPort? port) in ordered)
        {
            string name = input.Port.Value;
            seen[name] = seen.GetValueOrDefault(name) + 1;
            string header = totals[name] > 1 ? $"{name} {seen[name]}" : name;
            items.Add(new PageTimelineItem(
                $"input-message:{index}:{name}",
                header,
                MessageText(input, port),
                Tone.Normal,
                Tone.Normal,
                Expanded: false));
        }

        if (items.Count == 0)
        {
            items.Add(new PageTimelineItem(
                "inputs",
                "输入 0 条",
                "没有上下文消息。",
                Tone.Hint,
                Tone.Hint,
                Expanded: false));
        }

        return items;
    }

    /// <summary>一条实际输入消息：端口说明存在时按执行时的拼法置于内容之前。</summary>
    private static string MessageText(ExecutionInputValue input, ExecutionInputPort? port)
    {
        if (port?.Description is not { } description || string.IsNullOrWhiteSpace(description))
        {
            return input.Text;
        }

        return $"输入端口「{input.Port.Value}」：{description.ReplaceLineEndings(" ").Trim()}\n{input.Text}";
    }

    /// <summary>输出取值项：先给契约端口与未交回端口，再按输出给出端口、类型、触发位、产出方、分段与完整内容，默认折叠。</summary>
    private static PageTimelineItem Outputs(ExecutionSnapshot execution)
    {
        IReadOnlyList<OutputEntry> outputs = OutputEntries(execution);
        List<string> lines = OutputPortLines(execution);
        if (outputs.Count == 0)
        {
            if (lines.Count == 0)
            {
                return new PageTimelineItem(
                    "outputs",
                    "输出 0 个",
                    "没有产出。",
                    Tone.Hint,
                    Tone.Hint,
                    Expanded: false);
            }

            lines.Add("没有产出。");

            return new PageTimelineItem(
                "outputs",
                "输出 0 个",
                string.Join('\n', lines),
                Tone.Normal,
                Tone.Normal,
                Expanded: false);
        }

        for (int index = 0; index < outputs.Count; index++)
        {
            AppendOutput(lines, outputs[index], index);
            if (index < outputs.Count - 1)
            {
                lines.Add(string.Empty);
            }
        }

        return new PageTimelineItem(
            "outputs",
            $"输出 {outputs.Count} 个",
            string.Join('\n', lines),
            Tone.Normal,
            Tone.Normal,
            Expanded: false);
    }

    /// <summary>通用输出端口状态：契约端口与仍未交回的契约端口。</summary>
    private static List<string> OutputPortLines(ExecutionSnapshot execution)
    {
        List<string> lines = [];
        string[] contractPorts =
        [
            .. execution.Request.OutputPorts
                .Where(port => port.Origin == ExecutionOutputOrigin.Contract)
                .Select(port => port.Name.Value),
        ];
        if (contractPorts.Length > 0)
        {
            AddField(lines, "契约端口", string.Join('、', contractPorts), width: 5);
        }

        string[] outstandingPorts =
        [
            .. ExecutionOutputRules.Missing(execution.Request, execution.Outputs.Outputs)
                .Where(port => port.Origin == ExecutionOutputOrigin.Contract)
                .Select(port => port.Name.Value),
        ];
        if (outstandingPorts.Length > 0)
        {
            AddField(lines, "未交回端口", string.Join('、', outstandingPorts), width: 5);
        }

        return lines;
    }

    /// <summary>一个输入的结构化正文：端口、类型、来源或分段，随后完整内容。</summary>
    private static void AppendInput(
        List<string> lines,
        ExecutionSnapshot execution,
        ExecutionInputValue input,
        int index)
    {
        lines.Add($"[{index + 1}] 端口  {input.Port.Value}");
        AddField(lines, "类型", InputKind(execution, input.Port));
        if (input.Parts.Count == 0)
        {
            AddField(lines, "来源", SourceText(input.Source, null));
            AddContent(lines, input.Text);

            return;
        }

        if (input.Parts.Count == 1)
        {
            AddField(lines, "来源", SourceText(input.Parts[0].Source, input.Source));
            AddContent(lines, input.Parts[0].Text);

            return;
        }

        AddField(lines, "分段", input.Parts.Count.ToString());
        AddParts(lines, input.Parts, input.Source);
    }

    /// <summary>一个输出的结构化正文：端口、类型、触发位、产出方、来源或分段，随后完整内容。</summary>
    private static void AppendOutput(List<string> lines, OutputEntry output, int index)
    {
        lines.Add($"[{index + 1}] 端口  {output.Port}");
        AddField(lines, "类型", output.Kind?.ToString() ?? "—", width: 5);
        AddField(lines, "触发", output.Fires ? "是" : "否", width: 5);
        AddField(lines, "产出方", output.Source, width: 5);
        if (output.Parts.Count == 0)
        {
            AddContent(lines, output.Text);

            return;
        }

        if (output.Parts.Count == 1)
        {
            if (output.Parts[0].Source is { Length: > 0 } source)
            {
                AddField(lines, "来源", source, width: 5);
            }

            AddContent(lines, output.Parts[0].Text);

            return;
        }

        AddField(lines, "分段", output.Parts.Count.ToString(), width: 5);
        AddParts(lines, output.Parts, fallbackSource: null);
    }

    /// <summary>把最终产出拆成逐端口条目，文本产出映射为内容端口。</summary>
    private static IReadOnlyList<OutputEntry> OutputEntries(ExecutionSnapshot execution) =>
        execution.Output switch
        {
            null => [],
            { Kind: ExecutionOutputKind.Content } output =>
            [
                new OutputEntry(
                    FlowExecutionOutputs.ContentPort,
                    ExecutionPortKind.Text,
                    Fires: true,
                    "流程",
                    output.Content,
                    []),
            ],
            { Values: var values } =>
            [
                .. values.Select(value => OutputEntryOf(execution, value)),
            ],
        };

    private static OutputEntry OutputEntryOf(ExecutionSnapshot execution, ExecutionOutputValue value)
    {
        ExecutionOutputPort? port = execution.Request.OutputPorts
            .FirstOrDefault(candidate => candidate.Name == value.Port);

        return new OutputEntry(
            value.Port.Value,
            port?.Kind,
            value.Fires,
            OutputOrigin(execution, value.Port),
            value.Text,
            value.Parts);
    }

    private static ExecutionInputPort? InputPort(ExecutionSnapshot execution, ExecutionPortName port) =>
        execution.Request.InputPorts.FirstOrDefault(candidate => candidate.Name == port);

    private static string InputKind(ExecutionSnapshot execution, ExecutionPortName port) =>
        InputPort(execution, port)?.Kind.ToString() ?? "—";

    private static string OutputOrigin(ExecutionSnapshot execution, ExecutionPortName port) =>
        execution.Outputs.Outputs.ContractOutputs.ContainsKey(port)
            ? "契约"
            : execution.Outputs.Outputs.ExecutorOutputs.ContainsKey(port)
                ? "执行器"
                : "—";

    private static void AddField(List<string> lines, string label, string value, int width = 3) =>
        lines.Add("    " + label.PadRight(width) + "  " + value);

    private static void AddContent(List<string> lines, string? text)
    {
        lines.Add("    内容");
        if (string.IsNullOrWhiteSpace(text))
        {
            lines.Add("      —");

            return;
        }

        lines.AddRange(RecordText.Lines(text).Select(line => $"      {line}"));
    }

    private static void AddParts(
        List<string> lines,
        IReadOnlyList<ExecutionValuePart> parts,
        string? fallbackSource)
    {
        lines.Add("    内容");
        for (int index = 0; index < parts.Count; index++)
        {
            lines.Add($"      [{index + 1}] 来源  {SourceText(parts[index].Source, fallbackSource)}");
            if (string.IsNullOrWhiteSpace(parts[index].Text))
            {
                lines.Add("        —");

                continue;
            }

            lines.AddRange(RecordText.Lines(parts[index].Text).Select(line => $"        {line}"));
        }
    }

    private static string SourceText(string? source, string? fallback) =>
        source is { Length: > 0 } ? source : fallback is { Length: > 0 } ? fallback : "—";

    /// <summary>失败说明项：逐条保留原始换行，正文完整，默认折叠。</summary>
    private static PageTimelineItem Failures(ExecutionSnapshot execution)
    {
        List<string> lines = [];
        foreach (string failure in execution.Failures)
        {
            if (string.IsNullOrWhiteSpace(failure))
            {
                lines.Add("—");

                continue;
            }

            string[] parts = RecordText.Lines(failure);
            lines.Add(parts[0]);
            lines.AddRange(parts.Skip(1).Select(line => $"  {line}"));
        }

        return new PageTimelineItem(
            "failures",
            $"失败 {execution.Failures.Count} 条",
            string.Join('\n', lines),
            Tone.Error,
            Tone.Error,
            Expanded: false);
    }

    /// <summary>过程记录项：按发生顺序给出全部记录，正文完整，默认折叠；空提示项的初始展开状态由调用页面给出。</summary>
    private static List<PageTimelineItem> Records(
        TaskSnapshot task,
        ExecutionId? execution,
        bool withExecution,
        string emptyHint,
        bool emptyExpanded)
    {
        List<PageTimelineItem> items = [];
        for (int index = 0; index < task.RecordEntries.Count; index++)
        {
            ProcessRecordEntry entry = task.RecordEntries[index];
            if (execution is { } id && entry.Execution != id)
            {
                continue;
            }

            items.Add(Record(entry, index, withExecution));
        }

        if (items.Count == 0)
        {
            items.Add(new PageTimelineItem(
                "records-empty",
                "过程记录 0 条",
                emptyHint,
                Tone.Hint,
                Tone.Hint,
                Expanded: emptyExpanded));
        }

        return items;
    }

    /// <summary>一条记录项：头部给序号、时间、执行与标签，正文给完整原文。</summary>
    private static PageTimelineItem Record(ProcessRecordEntry entry, int index, bool withExecution)
    {
        List<string> parts = [$"#{index}", Labels.Clock(entry.At)];
        if (withExecution && entry.Execution is { } execution)
        {
            parts.Add($"执行 #{execution}");
        }

        parts.Add(entry.Label);
        if (entry.Level == ProcessRecordLevel.Warning)
        {
            parts.Add("警告");
        }
        else if (entry.Level == ProcessRecordLevel.Error)
        {
            parts.Add("错误");
        }

        Tone tone = ToneTable.Of(entry.Level);

        return new PageTimelineItem(
            $"record:{entry.At.UtcTicks}:{entry.Execution?.Value}:{entry.Format}:{entry.Label}:{index}",
            string.Join(" · ", parts),
            entry.Text,
            tone,
            entry.Level == ProcessRecordLevel.Information ? Tone.Normal : tone,
            Expanded: false);
    }

    /// <summary>表现段转成完整文本：字段一行，文本按行，表格按列连接，树按层缩进。</summary>
    private static string Flatten(FlowPresentationSection section)
    {
        List<string> lines = [];
        foreach (FlowSectionElement element in section.Elements)
        {
            switch (element)
            {
                case FlowSectionElement.Field field:
                    lines.Add($"{field.Name}：{field.Value}");

                    break;

                case FlowSectionElement.Text text:
                    lines.AddRange(text.Lines);

                    break;

                case FlowSectionElement.Table table:
                    lines.Add(string.Join(" | ", table.Headers));
                    lines.AddRange(table.Rows.Select(row => string.Join(" | ", row)));

                    break;

                case FlowSectionElement.Tree tree:
                    AddTree(lines, tree.Nodes, 0);

                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(section), element.GetType().Name);
            }
        }

        return string.Join('\n', lines);
    }

    private static void AddTree(List<string> lines, IReadOnlyList<FlowSectionNode> nodes, int depth)
    {
        string indent = new(' ', depth * 2);
        foreach (FlowSectionNode node in nodes)
        {
            lines.Add($"{indent}{node.Label}");
            AddTree(lines, node.Children, depth + 1);
        }
    }

    private sealed record OutputEntry(
        string Port,
        ExecutionPortKind? Kind,
        bool Fires,
        string Source,
        string? Text,
        IReadOnlyList<ExecutionValuePart> Parts);
}
