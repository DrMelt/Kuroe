using Kuroe.Console.Ports;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>执行详情的内容构建：概要字段块含任务、节点、轮次、状态、请求次数、模型、用量、上下文、失败条数、恢复数据、
/// 继续来源与起止耗时，未收口时状态后附当前活动；概要之后依次是输入取值表、契约端口表、失败说明文本块与过程记录文本块。
/// 契约端口只在模型节点出现，且只为需要交回的端口列出。</summary>
internal static class ExecutionDetailBlocks
{
    /// <summary>只对模型节点显示契约端口的节点种类名，与流程文件里的 Kind 取值一致。</summary>
    private const string LlmKind = "Llm";

    /// <summary>执行详情概要之后的块，按块序。</summary>
    /// <param name="task">执行所属的任务快照。</param>
    /// <param name="execution">执行快照。</param>
    public static IReadOnlyList<IPageBlock> Of(TaskSnapshot task, ExecutionSnapshot execution)
    {
        List<IPageBlock> blocks = [];
        AddInputs(blocks, execution);

        // 契约端口只对模型节点的执行出现，节点种类取执行所属步骤在视图里的声明；
        // 视图里找不到该步骤时不据以隐藏，端口照常列出
        if (ShowsPorts(task, execution))
        {
            AddPorts(blocks, execution);
        }

        AddFailures(blocks, execution);
        blocks.Add(new PageTextBlock(ScopedJournalLines(execution), "过程记录")
        {
            Key = PageKeys.Execution(execution.Id),
            Focusable = true,
        });

        return blocks;
    }

    /// <summary>执行详情的概要字段块。</summary>
    /// <param name="task">执行所属的任务快照。</param>
    /// <param name="execution">执行快照。</param>
    /// <param name="now">取当前时刻以算未收口执行的耗时。</param>
    public static PageFieldBlock Detail(TaskSnapshot task, ExecutionSnapshot execution, DateTimeOffset now) =>
        new(Fields(task, execution, now), "概要");

    /// <summary>概要字段：任务、节点、轮次、状态、请求次数、模型、用量、上下文、失败条数、恢复数据、继续来源与起止耗时。
    /// 失败字段只在有失败时出现，失败说明另起文本块。</summary>
    private static List<PageField> Fields(
        TaskSnapshot task,
        ExecutionSnapshot execution,
        DateTimeOffset now)
    {
        List<PageField> fields =
        [
            new("任务", Truncation.Marked($"{task.Id} {task.Title}", Truncation.ValueLimit), Tone.Normal),
            new("节点", execution.Request.Step.Value, Tone.Normal),
            new("轮次", $"第 {task.RoundOf(execution)} 轮", Tone.Normal),
            new("状态", Labels.Activity(execution.State, execution.Progress), Tone.Normal),
            new("请求次数", Labels.Requests(execution.Usage), Tone.Normal),
            new("模型", Model(task, execution), Tone.Normal),
        ];

        fields.AddRange(Labels.TokenEntries(execution.Usage)
            .Select(entry => new PageField(entry.Label, entry.Value, Tone.Normal)));

        fields.Add(new PageField("上下文", Labels.Context(execution.Usage), Tone.Normal));

        if (execution.Failures.Count > 0)
        {
            fields.Add(new PageField("失败", $"{execution.Failures.Count} 条", Tone.Error));
        }

        fields.Add(new PageField("恢复数据", execution.RestoreData is null ? "无" : "有", Tone.Normal));
        fields.Add(new PageField("继续来源", execution.ContinuedFrom?.ToString() ?? "—", Tone.Normal));
        fields.Add(new PageField("开始", Labels.Clock(execution.StartedAt), Tone.Normal));
        fields.Add(new PageField("结束", Labels.Clock(execution.FinishedAt), Tone.Normal));
        fields.Add(new PageField(
            "耗时",
            Labels.Elapsed((execution.FinishedAt ?? now) - (execution.StartedAt ?? execution.CreatedAt)),
            Tone.Normal));

        return fields;
    }

    /// <summary>该执行是否列出契约端口：所属步骤声明为非模型节点时不列，找不到所属步骤时照常列出。</summary>
    /// <param name="task">执行所属的任务快照。</param>
    /// <param name="execution">执行快照。</param>
    private static bool ShowsPorts(TaskSnapshot task, ExecutionSnapshot execution)
    {
        FlowStepView? owner = task.View.Steps
            .FirstOrDefault(step => step.Executions.Any(found => found.Id == execution.Id.Value));

        return owner is null || string.Equals(owner.Kind, LlmKind, StringComparison.Ordinal);
    }

    /// <summary>输入取值表格块：来源、目标输入端口与内容分列，内容一行内截断并标注；没有输入时给提示条目。</summary>
    private static void AddInputs(List<IPageBlock> blocks, ExecutionSnapshot execution)
    {
        if (execution.Request.Inputs.Count == 0)
        {
            blocks.Add(new PageEntryBlock(
                [PageEntry.Plain("没有取到任何来源内容。", Tone.Hint)],
                "输入取值 0 条"));

            return;
        }

        List<PageTableRow> rows =
        [
            .. execution.Request.Inputs.Select(value => new PageTableRow(
            [
                value.Source is { Length: > 0 } source ? source : "—",
                value.Port.Value,
                Truncation.Marked(value.Text, Truncation.ValueLimit),
            ])),
        ];

        blocks.Add(new PageTableBlock(new PageTable(["来源", "端口", "内容"], rows))
        {
            Title = $"输入取值 {rows.Count} 条",
            ScrollsWithRegion = true,
        });
    }

    /// <summary>契约端口表格块：端口、类型、模式与说明分列；只有模型节点的执行出现，没有端口时给提示条目。</summary>
    private static void AddPorts(List<IPageBlock> blocks, ExecutionSnapshot execution)
    {
        IReadOnlyList<ExecutionOutputPort> ports =
            [.. execution.Request.OutputPorts.Where(port => port.Required)];
        if (ports.Count == 0)
        {
            blocks.Add(new PageEntryBlock(
                [PageEntry.Plain("本次执行没有需要交回的端口。", Tone.Hint)],
                "契约端口 0 个"));

            return;
        }

        List<PageTableRow> rows =
        [
            .. ports.Select(port => new PageTableRow(
            [
                port.Name.Value,
                port.Kind.ToString(),
                port.CarriesTrigger ? "Trigger" : "Plain",
                port.Description is { Length: > 0 } text
                    ? Truncation.Marked(text, Truncation.PortLimit)
                    : "—",
            ],
                Tone: Tone.Hint)),
        ];

        blocks.Add(new PageTableBlock(new PageTable(["端口", "类型", "模式", "说明"], rows))
        {
            Title = $"契约端口 {ports.Count} 个",
            ScrollsWithRegion = true,
        });
    }

    /// <summary>失败说明文本块：逐条保留原始换行，每条按错误色呈现。</summary>
    private static void AddFailures(List<IPageBlock> blocks, ExecutionSnapshot execution)
    {
        if (execution.Failures.Count == 0)
        {
            return;
        }

        List<ContentLine> lines = [];
        foreach (string failure in execution.Failures)
        {
            if (string.IsNullOrWhiteSpace(failure))
            {
                lines.Add(new ContentLine("  —", Tone.Error));

                continue;
            }

            string[] parts = JournalText.Lines(failure);
            lines.Add(new ContentLine($"  {parts[0]}", Tone.Error));
            lines.AddRange(parts.Skip(1)
                .Select(line => new ContentLine($"    {line}", Tone.Error)));
        }

        blocks.Add(new PageTextBlock(lines, $"失败 {execution.Failures.Count} 条"));
    }

    /// <summary>本次执行使用的模型：按任务视图里该执行所属的步骤取模板绑定的模型名，取不到时给占位。
    /// 执行归属取步骤自己的执行列表，与流程实现如何拼步骤标识无关。</summary>
    private static string Model(TaskSnapshot task, ExecutionSnapshot execution) =>
        task.View.Steps
            .Where(step => step.Executions.Any(found => found.Id == execution.Id.Value))
            .Select(step => step.Model)
            .FirstOrDefault(model => model is { Length: > 0 }) ?? "—";

    /// <summary>过程记录：按级别着色，未收口时没有记录提示只在运行中可见。</summary>
    private static IReadOnlyList<ContentLine> ScopedJournalLines(ExecutionSnapshot execution) =>
        execution.Journal.Count == 0 && !execution.State.IsLive()
            ? [new ContentLine("过程记录只在运行中可见。", Tone.Hint)]
            : JournalLines.Of(execution.Journal);
}