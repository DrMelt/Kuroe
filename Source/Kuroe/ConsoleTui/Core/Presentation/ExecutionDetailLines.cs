using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>执行详情的内容构建：概要含任务、节点、轮次、请求次数、模型、用量、上下文、状态、恢复数据、
/// 继续来源与起止耗时，未收口时状态后附当前活动；输入取值分来源与端口并标注截断；
/// 契约端口只在模型节点出现，且只为需要交回的端口列出，说明过长时同样截断并标注；
/// 过程记录按级别着色。只给行，渲染由界面决定。</summary>
internal static class ExecutionDetailLines
{
    /// <summary>只对模型节点显示契约端口的节点种类名，与流程文件里的 Kind 取值一致。</summary>
    private const string LlmKind = "Llm";

    /// <summary>执行详情的正文行。</summary>
    /// <param name="task">执行所属的任务快照。</param>
    /// <param name="execution">执行快照。</param>
    /// <param name="now">取当前时刻以算未收口执行的耗时。</param>
    public static IReadOnlyList<ContentLine> Of(
        TaskSnapshot task,
        ExecutionSnapshot execution,
        DateTimeOffset now)
    {
        List<ContentLine> lines =
        [
            Field("任务", $"{task.Id} {task.Title}"),
            Field("节点", execution.Request.Step.Value),
            Field("轮次", $"第 {task.RoundOf(execution)} 轮"),
            Field("请求", Labels.Requests(execution.Usage)),
            Field("模型", Model(task, execution)),
            .. Labels.TokenEntries(execution.Usage).Select(entry => Field(entry.Label, entry.Value)),
            Field("上下文", Labels.Context(execution.Usage)),
            Field("状态", Labels.Activity(execution.State, execution.Progress)),
            Field("恢复数据", execution.RestoreData is null ? "无" : "有"),
            Field("继续自", execution.ContinuedFrom?.ToString() ?? "—"),
            Field("开始", Labels.Clock(execution.StartedAt)),
            Field("结束", Labels.Clock(execution.FinishedAt)),
            Field("耗时", Labels.Elapsed((execution.FinishedAt ?? now) - (execution.StartedAt ?? execution.CreatedAt))),
        ];

        foreach (string failure in execution.Failures)
        {
            lines.Add(new ContentLine($"失败：{failure}", Tone.Error));
        }

        AddInputs(lines, execution);

        // 契约端口只对模型节点的执行出现，节点种类取执行所属步骤在视图里的声明；
        // 视图里找不到该步骤时不据以隐藏，端口照常列出
        if (ShowsPorts(task, execution))
        {
            AddPorts(lines, execution);
        }

        AddJournal(lines, execution);

        return lines;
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

    /// <summary>输入取值：来源与目标输入端口分列，内容一行内截断并标注。</summary>
    private static void AddInputs(List<ContentLine> lines, ExecutionSnapshot execution)
    {
        lines.Add(new ContentLine($"输入取值 {execution.Request.Inputs.Count} 条", Tone.Section));
        if (execution.Request.Inputs.Count == 0)
        {
            lines.Add(new ContentLine("没有取到任何来源内容。", Tone.Hint));

            return;
        }

        foreach (ExecutionInputValue value in execution.Request.Inputs)
        {
            lines.Add(new ContentLine(
                $"  {value.Source ?? "—"} · {value.Port.Value} · "
                + Truncation.Marked(value.Text, Truncation.ValueLimit),
                Tone.Normal));
        }
    }

    /// <summary>契约端口：只为需要交回的端口出现。</summary>
    private static void AddPorts(List<ContentLine> lines, ExecutionSnapshot execution)
    {
        IReadOnlyList<ExecutionOutputPort> ports =
            [.. execution.Request.OutputPorts.Where(port => port.Required)];
        lines.Add(new ContentLine($"契约端口 {ports.Count} 个", Tone.Section));
        if (ports.Count == 0)
        {
            lines.Add(new ContentLine("本次执行没有需要交回的端口。", Tone.Hint));

            return;
        }

        foreach (ExecutionOutputPort port in ports)
        {
            string description = port.Description is { Length: > 0 } text
                ? Truncation.Marked(text, Truncation.PortLimit)
                : string.Empty;
            lines.Add(new ContentLine(
                $"  {port.Name.Value} · {port.Kind} · {(port.CarriesTrigger ? "Trigger" : "Plain")}"
                + $" · {description}",
                Tone.Hint));
        }
    }

    /// <summary>本次执行使用的模型：按任务视图里该执行所属的步骤取模板绑定的模型名，取不到时给占位。
    /// 执行归属取步骤自己的执行列表，与流程实现如何拼步骤标识无关。</summary>
    private static string Model(TaskSnapshot task, ExecutionSnapshot execution) =>
        task.View.Steps
            .Where(step => step.Executions.Any(found => found.Id == execution.Id.Value))
            .Select(step => step.Model)
            .FirstOrDefault(model => model is { Length: > 0 }) ?? "—";

    /// <summary>过程记录：按级别着色，未收口时没有记录提示只在运行中可见。</summary>
    private static void AddJournal(List<ContentLine> lines, ExecutionSnapshot execution)
    {
        lines.Add(new ContentLine("过程记录", Tone.Section));
        if (execution.Journal.Count == 0 && !execution.State.IsLive())
        {
            lines.Add(new ContentLine("过程记录只在运行中可见。", Tone.Hint));

            return;
        }

        lines.AddRange(JournalLines.Of(execution.Journal));
    }

    /// <summary>一行字段：标签与取值。</summary>
    private static ContentLine Field(string label, string value) =>
        new($"{label}：{value}", Tone.Normal);
}