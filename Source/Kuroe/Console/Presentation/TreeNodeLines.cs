using Kuroe.Console.PortContract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>任务节点树的内容构建：开始端口是根，分组按父分组链成层，步骤挂在其分组之下，执行挂在所属步骤之下，
/// 等待中的步骤给出等待种类与提问。层级只由树块承载，不再以缩进文本重复。</summary>
internal static class TreeNodeLines
{
    /// <summary>任务节点树：开始端口为根，其后是各棵分组与根级步骤。</summary>
    /// <param name="task">任务快照。</param>
    /// <param name="now">取当前时刻以算未收口执行的耗时。</param>
    public static PageTree Tree(TaskSnapshot task, DateTimeOffset now)
    {
        Dictionary<string, FlowStepView> steps = task.View.Steps.ToDictionary(step => step.Path, StringComparer.Ordinal);
        List<Branch> roots = [];
        Dictionary<string, Branch> groups = new(StringComparer.Ordinal);

        foreach (FlowGroupView group in task.View.Groups)
        {
            Branch branch = new(GroupText(group, steps));
            groups[group.Path] = branch;
            if (group.ParentGroupPath is { Length: > 0 } parent && groups.TryGetValue(parent, out Branch? owner))
            {
                owner.Add(branch);
            }
            else
            {
                roots.Add(branch);
            }
        }

        foreach (FlowStepView step in task.View.Steps)
        {
            Branch branch = new(StepText(task, step));
            branch.AddRange(step.Executions
                .OrderBy(execution => execution.Id)
                .Select(execution => new Branch(ExecutionText(execution, now))));
            if (step.GroupPath is { Length: > 0 } owner && groups.TryGetValue(owner, out Branch? group))
            {
                group.Add(branch);
            }
            else
            {
                roots.Add(branch);
            }
        }

        List<Branch> all = [new(StartPorts(task)), .. roots];

        return new PageTree([.. all.Select(branch => branch.Freeze())]);
    }

    /// <summary>开始端口一行的文本：端口名与取值。</summary>
    /// <param name="task">任务快照。</param>
    public static string StartPorts(TaskSnapshot task)
    {
        IReadOnlyList<FlowPortView> ports = task.View.StartPorts;
        string text = ports.Count == 0
            ? "—"
            : string.Join('、', ports.Select(port => port.Text ?? port.Name));

        return $"开始端口：{text}";
    }

    /// <summary>分组节点：标签、容器状态与成员完成进度。</summary>
    private static string GroupText(FlowGroupView group, Dictionary<string, FlowStepView> steps)
    {
        int total = group.Members.Count;
        int done = group.Members.Count(member =>
            steps.TryGetValue(member, out FlowStepView? step) && step.State == FlowItemState.Done);

        return $"{group.Label} · 容器 · {Labels.Of(group.State)} · 成员 {done}/{total} 完成";
    }

    /// <summary>步骤节点：标签、种类、状态或等待、阻塞原因与执行次数。</summary>
    private static string StepText(TaskSnapshot task, FlowStepView step)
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

        return string.Join(" · ", parts);
    }

    /// <summary>一条执行：执行号、轮次、状态、耗时与失败条数，未收口时状态后附当前活动。</summary>
    private static string ExecutionText(FlowExecutionView execution, DateTimeOffset now)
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

        return string.Join(" · ", parts);
    }

    /// <summary>构造过程中的节点：文本与子节点，可继续追加子节点。</summary>
    /// <param name="text">节点文本。</param>
    private sealed class Branch(string text)
    {
        private readonly List<Branch> _children = [];

        public void Add(Branch child) => _children.Add(child);

        public void AddRange(IEnumerable<Branch> children) => _children.AddRange(children);

        public PageTreeNode Freeze() => new(text, [.. _children.Select(child => child.Freeze())]);
    }
}