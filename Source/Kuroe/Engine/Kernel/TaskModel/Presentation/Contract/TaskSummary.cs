using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Kernel.TaskModel.Presentation.Contract;

/// <summary>任务在某一刻的概要：只含列表呈现所需字段，不含执行、过程记录与开始文本。</summary>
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
