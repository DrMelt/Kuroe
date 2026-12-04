using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>任务节点树的内容构建：按流程视图列出分组、步骤与执行，执行作为步骤的子行，
/// 等待中的步骤给出等待种类与提问，缩进表达层级。只给行，渲染由界面决定。</summary>
internal static class TreeNodeLines
{
    /// <summary>每深一层的缩进。</summary>
    public const string Indent = "  ";

    /// <summary>节点树的正文行。</summary>
    /// <param name="task">任务快照。</param>
    /// <param name="now">取当前时刻以算未收口执行的耗时。</param>
    public static IReadOnlyList<ContentLine> Of(TaskSnapshot task, DateTimeOffset now)
    {
        Dictionary<string, string> parents = [];
        foreach (FlowGroupView group in task.View.Groups)
        {
            if (group.ParentGroupPath is { } parent)
            {
                parents[group.Path] = parent;
            }
        }

        Dictionary<string, FlowStepView> steps = task.View.Steps.ToDictionary(step => step.Path, StringComparer.Ordinal);
        List<ContentLine> lines = [StartPorts(task)];

        foreach (FlowGroupView group in task.View.Groups)
        {
            lines.Add(GroupLine(group, Depth(group.Path, parents), steps));
        }

        foreach (FlowStepView step in task.View.Steps)
        {
            int depth = Depth(step.GroupPath, parents);
            lines.Add(StepLine(task, step, depth));
            lines.AddRange(step.Executions
                .OrderBy(execution => execution.Id)
                .Select(execution => ExecutionLine(execution, depth + 1, now)));
        }

        return lines;
    }

    /// <summary>开始端口一行：端口名与取值。</summary>
    private static ContentLine StartPorts(TaskSnapshot task)
    {
        IReadOnlyList<FlowPortView> ports = task.View.StartPorts;
        string text = ports.Count == 0
            ? "—"
            : string.Join('、', ports.Select(port => port.Text ?? port.Name));

        return new ContentLine($"开始端口：{text}", Tone.Hint);
    }

    /// <summary>分组一行：标签、容器状态与成员完成进度。</summary>
    private static ContentLine GroupLine(
        FlowGroupView group,
        int depth,
        Dictionary<string, FlowStepView> steps)
    {
        int total = group.Members.Count;
        int done = group.Members.Count(member =>
            steps.TryGetValue(member, out FlowStepView? step) && step.State == FlowItemState.Done);

        return new ContentLine(
            $"{Pad(depth)}{group.Label} · 容器 · {Labels.Of(group.State)} · 成员 {done}/{total} 完成",
            ToneTable.Of(group.State));
    }

    /// <summary>步骤一行：标签、种类、状态或等待、阻塞原因与执行次数。</summary>
    private static ContentLine StepLine(TaskSnapshot task, FlowStepView step, int depth)
    {
        List<string> parts = [step.Label, step.Kind];

        PendingStepView? waiting = task.Pending.FirstOrDefault(pending => pending.Path == step.Path);
        if (waiting is not null)
        {
            parts.Add(waiting.Question is { Length: > 0 } question
                ? $"{Labels.Of(waiting.Kind)}：{Truncation.Marked(question, Truncation.QuestionLimit)}"
                : Labels.Of(waiting.Kind));
        }
        else
        {
            parts.Add(Labels.Of(step.State));
        }

        if (step.Block is { } block)
        {
            parts.Add($"阻塞原因 {Truncation.Marked(block, Truncation.BlockLimit)}");
        }

        if (step.CanRestore)
        {
            parts.Add("可恢复");
        }

        if (step.ExecutionCount > 0)
        {
            parts.Add($"执行 {step.ExecutionCount} 次");
        }

        Tone tone = waiting is not null || step.Block is not null ? Tone.Warning : ToneTable.Of(step.State);

        return new ContentLine($"{Pad(depth)}{string.Join(" · ", parts)}", tone);
    }

    /// <summary>一条执行：执行号、轮次、状态、耗时与失败条数，未收口时状态后附当前活动。</summary>
    private static ContentLine ExecutionLine(FlowExecutionView execution, int depth, DateTimeOffset now)
    {
        List<string> parts =
        [
            $"执行 #{execution.Id}",
            $"第 {execution.Round} 轮",
            Labels.Activity(execution.State, execution.Progress),
            Labels.Elapsed(execution.ElapsedAt(now)),
        ];
        if (execution.Failures.Count > 0)
        {
            parts.Add($"失败 {execution.Failures.Count} 条");
        }

        return new ContentLine($"{Pad(depth)}{string.Join(" · ", parts)}", ToneTable.Of(execution.State));
    }

    /// <summary>按父分组链算缩进深度，父分组不在表里即根级。</summary>
    private static int Depth(string? path, Dictionary<string, string> parents)
    {
        int depth = 0;
        string? current = path;
        while (current is { Length: > 0 } && parents.TryGetValue(current, out string? parent))
        {
            depth++;
            current = parent;
        }

        return depth;
    }

    /// <summary>按深度给出的缩进。</summary>
    private static string Pad(int depth) => string.Concat(Enumerable.Repeat(Indent, depth));
}