using Kuroe.Console.Navigation;
using Kuroe.Console.PortContract;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>任务概览的内容构建：字段段给出状态、进度、当前活动、流程、任务键与时间，随后是任务输入文本段、
/// 待处理与阻塞两个表格段和执行表格段。长文本保留原始换行，集合按列承载，集合为空时不出现该段。</summary>
internal static class TaskOverview
{
    /// <summary>任务概览的段，按段序。</summary>
    /// <param name="task">任务快照。</param>
    /// <param name="now">取当前时刻以算未收口执行的耗时。</param>
    public static IReadOnlyList<PageSegment> Segments(TaskSnapshot task, DateTimeOffset now)
    {
        List<PageSegment> segments = [new PageSegment.Fields(Fields(task)) { Title = "任务" }];
        AddInputs(segments, task);
        AddPending(segments, task);
        AddBlocked(segments, task);
        AddExecutions(segments, task, now);

        return segments;
    }

    /// <summary>字段：状态、进度、当前活动、流程、任务键、创建时间与最近活动。</summary>
    /// <param name="task">任务快照。</param>
    private static List<PageField> Fields(TaskSnapshot task)
    {
        (string current, Tone currentTone) = TaskProgressText.Current(task);

        return
        [
            new PageField("状态", Labels.Of(task.State), ToneTable.Of(task.State)),
            new PageField("进度", TaskProgressText.WithLive(task), Tone.Normal),
            new PageField("当前", current, currentTone),
            new PageField("流程", task.View.Name, Tone.Normal),
            new PageField("任务键", task.Id.Value, Tone.Hint),
            new PageField("创建时间", Labels.Clock(task.CreatedAt), Tone.Hint),
            new PageField("最近活动", Labels.Clock(task.LastActivityAt), Tone.Hint),
        ];
    }

    /// <summary>任务输入文本段：按开始端口逐个给出端口名与内容，内容保留原始换行。</summary>
    private static void AddInputs(List<PageSegment> segments, TaskSnapshot task)
    {
        if (task.Inputs.Values.Count == 0)
        {
            return;
        }

        List<PageLine> lines = [];
        foreach (StartInput input in task.Inputs.Values)
        {
            lines.Add(PageLine.Hint($"  {input.Port.Value}"));
            if (string.IsNullOrWhiteSpace(input.Text))
            {
                lines.Add(PageLine.Hint("    —"));

                continue;
            }

            lines.AddRange(RecordText.Lines(input.Text).Select(line => PageLine.Plain($"    {line}")));
        }

        segments.Add(new PageSegment.Text(lines) { Title = $"任务输入 {task.Inputs.Values.Count} 项" });
    }

    /// <summary>待处理表格段：节点、等待种类与提问，行色调为警告色。</summary>
    private static void AddPending(List<PageSegment> segments, TaskSnapshot task)
    {
        if (task.Pending.Count == 0)
        {
            return;
        }

        List<PageTableRow> rows =
        [
            .. task.Pending.Select(step => new PageTableRow(
            [
                step.Path,
                Labels.Of(step.Kind),
                step.Question is { Length: > 0 } question
                    ? Truncation.Marked(question, Truncation.QuestionLimit)
                    : "—",
            ],
                Tone: Tone.Warning)),
        ];

        segments.Add(new PageSegment.Table(new PageTable(["节点", "种类", "提问"], rows))
        {
            Title = $"待处理 {task.Pending.Count} 项",
            ScrollsWithRegion = true,
        });
    }

    /// <summary>阻塞表格段：节点、是否可恢复与原因，行色调为警告色。</summary>
    private static void AddBlocked(List<PageSegment> segments, TaskSnapshot task)
    {
        IReadOnlyList<FlowStepView> blocked = [.. task.View.Steps.Where(step => step.Block is not null)];
        if (blocked.Count == 0)
        {
            return;
        }

        List<PageTableRow> rows =
        [
            .. blocked.Select(step => new PageTableRow(
            [
                step.Path,
                step.CanRestore ? "可恢复" : "—",
                Truncation.Marked(step.Block ?? string.Empty, Truncation.BlockLimit),
            ],
                Tone: Tone.Warning)),
        ];

        segments.Add(new PageSegment.Table(new PageTable(["节点", "可恢复", "原因"], rows))
        {
            Title = $"阻塞 {blocked.Count} 项",
            ScrollsWithRegion = true,
        });
    }

    /// <summary>执行表格段：按执行号列出全部执行，行携带打开执行详情的动作；没有执行时给一行提示。</summary>
    private static void AddExecutions(List<PageSegment> segments, TaskSnapshot task, DateTimeOffset now)
    {
        if (task.Executions.Count == 0)
        {
            segments.Add(new PageSegment.Text([PageLine.Hint("还没有执行。")]));

            return;
        }

        List<PageTableRow> rows = [];
        foreach (ExecutionSnapshot execution in task.Executions.OrderBy(execution => execution.Id.Value))
        {
            FlowStepView? owner = task.View.Steps.FirstOrDefault(step =>
                step.Executions.Any(found => found.Id == execution.Id.Value));
            string node = owner?.Path ?? execution.Request.Step.Value;
            PageDescriptor target = new(
                PageKeys.Execution(execution.Id),
                Labels.ExecutionPage(execution.Id, node),
                []);
            rows.Add(new PageTableRow(
            [
                $"#{execution.Id.Value}",
                node,
                $"第 {task.RoundOf(execution)} 轮",
                Labels.Of(execution.State),
                Activity(execution),
                Labels.Elapsed((execution.FinishedAt ?? now) - (execution.StartedAt ?? execution.CreatedAt)),
                execution.Failures.Count > 0 ? $"{execution.Failures.Count} 条" : "—",
            ],
                PageRowAction.Open(target),
                ToneTable.Of(execution.State)));
        }

        segments.Add(new PageSegment.Table(
            new PageTable(["执行", "节点", "轮次", "状态", "活动", "耗时", "失败"], rows))
        {
            Title = $"执行 {task.Executions.Count} 次",
            ScrollsWithRegion = true,
        });
    }

    /// <summary>一条执行的当前活动：未收口且有活动时给出截断后的活动，否则给占位。</summary>
    private static string Activity(ExecutionSnapshot execution) =>
        execution.State.IsLive() && execution.Progress is { Length: > 0 } activity
            ? Truncation.Marked(activity, Truncation.ActivityLimit)
            : "—";
}