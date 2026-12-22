namespace Kuroe.Flow.Graph.Contract.RuntimeGraph;

/// <summary>一个执行节点的执行状态。</summary>
public enum NodeState
{
    /// <summary>尚未激活或输入未齐备。</summary>
    Pending,

    /// <summary>有执行在跑。</summary>
    Running,

    /// <summary>停在执行失败或未收口，等待恢复、放行或终止。</summary>
    Blocked,

    /// <summary>产出已发布，后续不会再自动执行。</summary>
    Done,

    /// <summary>随任务取消而终止。</summary>
    Canceled,
}
