using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>任务快照替身：只给用例关心的字段，其余取固定值，待处理项由用例逐个给出。</summary>
internal static class TaskSnapshots
{
    /// <summary>带待处理项的任务快照。</summary>
    /// <param name="id">任务号的固定值。</param>
    /// <param name="pending">此刻等待外部输入的步骤。</param>
    public static TaskSnapshot Waiting(int id, params PendingStepView[] pending) =>
        Build(id) with { Pending = pending };

    /// <summary>没有待处理项的任务快照。</summary>
    /// <param name="id">任务号的固定值。</param>
    public static TaskSnapshot Settled(int id) => Build(id);

    private static TaskSnapshot Build(int id) => new(
        new TaskId(id),
        "示例任务",
        new StartInputs([]),
        new FlowView("默认", "Graph", null, [], [], []),
        TaskState.Running,
        0,
        [],
        0,
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
}