namespace Kuroe.FlowDescription.Definition.Contract.Nodes;

/// <summary>节点输出端口的产出方。</summary>
public enum NodeOutputOrigin
{
    /// <summary>由执行契约交回。</summary>
    Contract,

    /// <summary>由执行器直接产出。</summary>
    Executor,
}
