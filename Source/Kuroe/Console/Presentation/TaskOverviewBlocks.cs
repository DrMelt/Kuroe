using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>任务概览的内容构建：字段块给出输入取值、流程、步骤前沿与当前活动、完整任务键、状态、创建时间与最近活动，
/// 随后是待处理、阻塞与执行三个条目块，分区为空时沿用原提示条目，执行条目携带打开执行详情的动作。
/// 区块标题由块标题承担，条目文本不再以缩进表达层级。</summary>
internal static class TaskOverviewBlocks
{
    /// <summary>任务概览主内容的块，按块序。</summary>
    /// <param name="task">任务快照。</param>
    public static IReadOnlyList<IPageBlock> Blocks(TaskSnapshot task)
    {
        List<IPageBlock> blocks = [new PageFieldBlock(Fields(task), "任务")];
        AddPending(blocks, task);
        AddBlocked(blocks, task);
        AddExecutions(blocks, task);

        return blocks;
    }

    /// <summary>字段：输入取值、流程、进度、当前活动、任务键、状态、创建时间与最近活动。</summary>
    /// <param name="task">任务快照。</param>
    private static List<PageField> Fields(TaskSnapshot task)
    {
        List<PageField> fields = [];
        foreach (StartInput input in task.Inputs.Values)
        {
            fields.Add(new PageField($"输入 {input.Port}", input.Text, Tone.Normal));
        }

        (string current, Tone currentTone) = TaskProgressText.Current(task);
        fields.Add(new PageField("流程", task.View.Name, Tone.Normal));
        fields.Add(new PageField("进度", TaskProgressText.WithLive(task), Tone.Normal));
        fields.Add(new PageField("当前", current, currentTone));
        fields.Add(new PageField("任务键", task.Id.Value, Tone.Hint));
        fields.Add(new PageField("状态", Labels.Of(task.State), ToneTable.Of(task.State)));
        fields.Add(new PageField("创建时间", Labels.Clock(task.CreatedAt), Tone.Hint));
        fields.Add(new PageField("最近活动", Labels.Clock(task.LastActivityAt), Tone.Hint));

        return fields;
    }

    /// <summary>待处理条目块：路径、等待种类与提问，回答与批准不需要先看节点树。</summary>
    private static void AddPending(List<IPageBlock> blocks, TaskSnapshot task)
    {
        if (task.Pending.Count == 0)
        {
            return;
        }

        List<PageEntry> entries = [];
        foreach (PendingStepView step in task.Pending)
        {
            string question = step.Question is { Length: > 0 } text
                ? Truncation.Marked(text, Truncation.QuestionLimit)
                : "—";
            entries.Add(PageEntry.Plain($"{step.Path} · {Labels.Of(step.Kind)} · {question}", Tone.Warning));
        }

        blocks.Add(new PageEntryBlock(entries, $"待处理 {task.Pending.Count} 项"));
    }

    /// <summary>阻塞条目块：路径、是否可恢复与原因。</summary>
    private static void AddBlocked(List<IPageBlock> blocks, TaskSnapshot task)
    {
        IReadOnlyList<FlowStepView> blocked = [.. task.View.Steps.Where(step => step.Block is not null)];
        if (blocked.Count == 0)
        {
            return;
        }

        List<PageEntry> entries = [];
        foreach (FlowStepView step in blocked)
        {
            string restore = step.CanRestore ? "可恢复" : "—";
            string reason = Truncation.Marked(step.Block ?? string.Empty, Truncation.BlockLimit);
            entries.Add(PageEntry.Plain($"{step.Path} · {restore} · {reason}", Tone.Warning));
        }

        blocks.Add(new PageEntryBlock(entries, $"阻塞 {blocked.Count} 项"));
    }

    /// <summary>执行条目块：按执行节点列出执行，条目携带打开执行详情的动作；没有执行时给一行提示。</summary>
    private static void AddExecutions(List<IPageBlock> blocks, TaskSnapshot task)
    {
        IReadOnlyList<FlowStepView> executed = [.. task.View.Steps.Where(step => step.Executions.Count > 0)];
        if (executed.Count == 0)
        {
            blocks.Add(new PageEntryBlock([PageEntry.Plain("还没有执行。", Tone.Hint)]));

            return;
        }

        int total = executed.Sum(step => step.Executions.Count);
        List<PageEntry> entries = [];
        foreach (FlowStepView node in executed)
        {
            foreach (FlowExecutionView execution in node.Executions.OrderBy(execution => execution.Id))
            {
                ExecutionId id = new(execution.Id);
                PageDescriptor target = new(
                    PageKeys.Execution(id),
                    Labels.ExecutionPage(id, node.Path),
                    []);
                entries.Add(new PageEntry(
                    target.Key,
                    ExecutionText(node.Path, execution),
                    ToneTable.Of(execution.State),
                    PageRowAction.Open(target)));
            }
        }

        blocks.Add(new PageEntryBlock(entries, $"执行 {total} 次"));
    }

    /// <summary>一条执行：执行号、节点、轮次、状态、耗时与失败条数，未收口时状态后附当前活动。</summary>
    private static string ExecutionText(string node, FlowExecutionView execution)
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

        return string.Join(" · ", parts);
    }
}