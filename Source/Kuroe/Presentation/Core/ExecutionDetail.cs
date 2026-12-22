using Kuroe.Application.Contract;
using Kuroe.Presentation.Contract;

namespace Kuroe.Presentation;

/// <summary>执行详情的内容构建：正文是一条按次序排列的时间线，依次是概要、输入取值、输出取值、
/// 执行器表现或 LLM 执行信息、LLM 消息块、失败说明与过程记录。只有概要默认展开，其余项默认折叠。
/// 段内正文保留完整原文，展开与折叠由界面承担。</summary>
public sealed class ExecutionDetail
{
    /// <summary>执行详情的时间线段。</summary>
    /// <param name="task">执行所属的任务快照。</param>
    /// <param name="execution">执行快照。</param>
    /// <param name="now">取当前时刻以算未收口执行的耗时。</param>
    public static IReadOnlyList<PageSegment> Segments(
        TaskSnapshot task,
        ExecutionSnapshot execution,
        DateTimeOffset now) =>
        [ProcessTimeline.ForExecution(task, execution, now)];
}
