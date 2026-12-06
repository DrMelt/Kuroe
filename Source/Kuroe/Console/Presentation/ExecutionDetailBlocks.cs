using Kuroe.Console.Ports;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>执行详情的内容构建：概要字段块含任务、节点、轮次、请求次数、模型、用量、上下文、状态、失败、恢复数据、
/// 继续来源与起止耗时，未收口时状态后附当前活动；主内容依次是输入取值与契约端口两个条目块和过程记录文本块，
/// 契约端口只在模型节点出现，且只为需要交回的端口列出。区块标题由块标题承担，条目文本不再以缩进表达层级。</summary>
internal static class ExecutionDetailBlocks
{
    /// <summary>只对模型节点显示契约端口的节点种类名，与流程文件里的 Kind 取值一致。</summary>
    private const string LlmKind = "Llm";

    /// <summary>执行详情主内容的块，按块序。</summary>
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

    /// <summary>概要字段：任务、节点、轮次、请求、模型、用量、上下文、状态、失败、恢复数据、继续来源与起止耗时。
    /// 失败字段只在有失败时出现。</summary>
    private static List<PageField> Fields(
        TaskSnapshot task,
        ExecutionSnapshot execution,
        DateTimeOffset now)
    {
        List<PageField> fields =
        [
            new("任务", $"{task.Id} {task.Title}", Tone.Normal),
            new("节点", execution.Request.Step.Value, Tone.Normal),
            new("轮次", $"第 {task.RoundOf(execution)} 轮", Tone.Normal),
            new("请求", Labels.Requests(execution.Usage), Tone.Normal),
            new("模型", Model(task, execution), Tone.Normal),
        ];

        fields.AddRange(Labels.TokenEntries(execution.Usage)
            .Select(entry => new PageField(entry.Label, entry.Value, Tone.Normal)));

        fields.Add(new PageField("上下文", Labels.Context(execution.Usage), Tone.Normal));
        fields.Add(new PageField("状态", Labels.Activity(execution.State, execution.Progress), Tone.Normal));

        // 失败说明并入概要的失败字段，一次执行的失败逐条连接，不单占一块
        if (execution.Failures.Count > 0)
        {
            fields.Add(new PageField("失败", string.Join('；', execution.Failures), Tone.Error));
        }
        fields.Add(new PageField("恢复数据", execution.RestoreData is null ? "无" : "有", Tone.Normal));
        fields.Add(new PageField("继续自", execution.ContinuedFrom?.ToString() ?? "—", Tone.Normal));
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

    /// <summary>输入取值条目块：来源与目标输入端口分列，内容一行内截断并标注。</summary>
    private static void AddInputs(List<IPageBlock> blocks, ExecutionSnapshot execution)
    {
        List<PageEntry> entries = execution.Request.Inputs.Count == 0
            ? [PageEntry.Plain("没有取到任何来源内容。", Tone.Hint)]
            : [.. execution.Request.Inputs.Select(value => PageEntry.Plain(
                $"{value.Source ?? "—"} · {value.Port.Value}"
                + $" · {Truncation.Marked(value.Text, Truncation.ValueLimit)}",
                Tone.Normal))];

        blocks.Add(new PageEntryBlock(entries, $"输入取值 {execution.Request.Inputs.Count} 条"));
    }

    /// <summary>契约端口条目块：只为需要交回的端口出现。</summary>
    private static void AddPorts(List<IPageBlock> blocks, ExecutionSnapshot execution)
    {
        IReadOnlyList<ExecutionOutputPort> ports =
            [.. execution.Request.OutputPorts.Where(port => port.Required)];
        List<PageEntry> entries = ports.Count == 0
            ? [PageEntry.Plain("本次执行没有需要交回的端口。", Tone.Hint)]
            : [.. ports.Select(port => PageEntry.Plain(PortText(port), Tone.Hint))];

        blocks.Add(new PageEntryBlock(entries, $"契约端口 {ports.Count} 个"));
    }

    /// <summary>一个契约端口的一条：端口名、类型、模式与说明，说明过长时截断并标注。</summary>
    private static string PortText(ExecutionOutputPort port)
    {
        string description = port.Description is { Length: > 0 } text
            ? Truncation.Marked(text, Truncation.PortLimit)
            : string.Empty;

        return $"{port.Name.Value} · {port.Kind} · {(port.CarriesTrigger ? "Trigger" : "Plain")}"
            + $" · {description}";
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