using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>任务概览的内容构建：任务输入、流程、完整任务键、状态、创建时间与最近活动，
/// 随后是待处理节点、阻塞节点与执行清单。只给行，渲染由界面决定。</summary>
internal static class TaskOverviewLines
{
    /// <summary>任务概览的正文行。</summary>
    /// <param name="task">任务快照。</param>
    public static IReadOnlyList<ContentLine> Of(TaskSnapshot task)
    {
        List<ContentLine> lines = [];

        foreach (StartInput input in task.Inputs.Values)
        {
            lines.Add(Field($"输入 {input.Port}", input.Text, Tone.Normal));
        }

        lines.Add(Field("流程", task.View.Name, Tone.Normal));
        lines.Add(Field("任务键", task.Id.Value, Tone.Hint));
        lines.Add(Field("状态", Labels.Of(task.State), ToneTable.Of(task.State)));
        lines.Add(Field("创建时间", Labels.Clock(task.CreatedAt), Tone.Hint));
        lines.Add(Field("最近活动", Labels.Clock(task.LastActivityAt), Tone.Hint));

        AddPending(lines, task);
        AddBlocked(lines, task);
        AddExecutions(lines, task);

        return lines;
    }

    /// <summary>待处理节点：路径、等待种类与提问，回答与批准不需要先看节点树。</summary>
    private static void AddPending(List<ContentLine> lines, TaskSnapshot task)
    {
        if (task.Pending.Count == 0)
        {
            return;
        }

        lines.Add(new ContentLine($"待处理 {task.Pending.Count} 项", Tone.Section));
        foreach (PendingStepView step in task.Pending)
        {
            string question = step.Question is { Length: > 0 } text
                ? Truncation.Marked(text, Truncation.QuestionLimit)
                : "—";
            lines.Add(new ContentLine(
                $"  {step.Path} · {Labels.Of(step.Kind)} · {question}",
                Tone.Warning));
        }
    }

    /// <summary>阻塞节点：路径、是否可恢复与原因。</summary>
    private static void AddBlocked(List<ContentLine> lines, TaskSnapshot task)
    {
        IReadOnlyList<FlowStepView> blocked = [.. task.View.Steps.Where(step => step.Block is not null)];
        if (blocked.Count == 0)
        {
            return;
        }

        lines.Add(new ContentLine($"阻塞 {blocked.Count} 项", Tone.Section));
        foreach (FlowStepView step in blocked)
        {
            string restore = step.CanRestore ? "可恢复" : "—";
            string reason = Truncation.Marked(step.Block ?? string.Empty, Truncation.BlockLimit);
            lines.Add(new ContentLine($"  {step.Path} · {restore} · {reason}", Tone.Warning));
        }
    }

    /// <summary>执行清单：按执行节点列出执行，执行号是进入执行详情的入口。</summary>
    private static void AddExecutions(List<ContentLine> lines, TaskSnapshot task)
    {
        IReadOnlyList<FlowStepView> executed = [.. task.View.Steps.Where(step => step.Executions.Count > 0)];
        if (executed.Count == 0)
        {
            lines.Add(new ContentLine("还没有执行。", Tone.Hint));

            return;
        }

        int total = executed.Sum(step => step.Executions.Count);
        lines.Add(new ContentLine($"执行 {total} 次", Tone.Section));
        foreach (FlowStepView node in executed)
        {
            foreach (FlowExecutionView execution in node.Executions.OrderBy(execution => execution.Id))
            {
                lines.Add(new ContentLine(ExecutionLine(node.Path, execution), ToneTable.Of(execution.State)));
            }
        }
    }

    /// <summary>一条执行：执行号、节点、轮次、状态、耗时与失败条数，未收口时状态后附当前活动。</summary>
    private static string ExecutionLine(string node, FlowExecutionView execution)
    {
        List<string> parts =
        [
            $"执行 #{execution.Id}",
            node,
            $"第 {execution.Round} 轮",
            Labels.Activity(execution.State, execution.Progress),
            Labels.Elapsed(execution.ElapsedAt(execution.FinishedAt ?? execution.CreatedAt)),
        ];
        if (execution.Failures.Count > 0)
        {
            parts.Add($"失败 {execution.Failures.Count} 条");
        }

        return $"  {string.Join(" · ", parts)}";
    }

    /// <summary>一行字段：标签与取值。</summary>
    private static ContentLine Field(string label, string value, Tone tone) =>
        new($"{label}：{value}", tone);
}