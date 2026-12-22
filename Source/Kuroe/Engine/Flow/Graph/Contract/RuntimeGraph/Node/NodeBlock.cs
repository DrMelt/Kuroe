using Kuroe.Kernel.Execution.Contract.Identity;



namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;

/// <summary>节点停在阻塞时的原因、关联执行与时刻。关联执行是恢复载荷的来源执行，没有关联执行时不建立恢复计划。</summary>
public sealed record NodeBlock(
    string Summary,
    ExecutionId? Execution,
    DateTimeOffset At);
