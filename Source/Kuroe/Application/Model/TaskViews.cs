namespace Kuroe.Application.Model;

/// <summary>任务快照里一个正在等待外部输入的步骤。</summary>
public sealed record PendingStepView(string Path, PendingStepKind Kind, string? Question);

/// <summary>任务列表用的概要：只含列表呈现所需字段，不含执行与执行报告。</summary>
public sealed record TaskSummary(
    TaskId Id,
    string Title,
    string FlowName,
    TaskState State,
    int LiveExecutions,
    int ProgressSteps,
    int TotalSteps,
    int PendingCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivityAt);

/// <summary>任务在某一刻的只读形状。</summary>
public sealed record TaskSnapshot(
    TaskId Id,
    string Title,
    StartInputs Inputs,
    FlowView View,
    TaskState State,
    int LiveExecutions,
    IReadOnlyList<ProcessRecordEntry> RecordEntries,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActivityAt)
{
    /// <summary>执行快照，按提交顺序。</summary>
    public IReadOnlyList<ExecutionSnapshot> Executions { get; init; } = [];

    /// <summary>此刻等待外部输入的步骤。</summary>
    public IReadOnlyList<PendingStepView> Pending { get; init; } = [];

    /// <summary>任务启动时的开始端口文本。</summary>
    public FlowTexts? StartTexts { get; init; }

    /// <summary>流程的步骤数。</summary>
    public int TotalSteps => View.Steps.Count;

    /// <summary>已发布产出的最远步骤在步骤表里的位置。</summary>
    public int ProgressSteps =>
        View.Steps
            .Select((step, index) => (Step: step, Index: index))
            .Where(entry => entry.Step.State == FlowItemState.Done)
            .Select(entry => entry.Index + 1)
            .DefaultIfEmpty(0)
            .Max();

    /// <summary>该执行在所属目标上的轮次，按执行序列计算。</summary>
    public int RoundOf(ExecutionSnapshot execution)
    {
        int round = 0;
        foreach (ExecutionSnapshot candidate in Executions)
        {
            if (candidate.Request.Step == execution.Request.Step)
            {
                round++;
            }

            if (candidate.Id == execution.Id)
            {
                return round;
            }
        }

        return round;
    }

    /// <summary>只含列表呈现所需字段的概要。</summary>
    public TaskSummary Summary => new(
        Id,
        Title,
        View.Name,
        State,
        LiveExecutions,
        ProgressSteps,
        TotalSteps,
        Pending.Count,
        CreatedAt,
        LastActivityAt);
}

