namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>节点启动方式：来源驱动、静态输入就绪后执行一次、外部激活。</summary>
public enum FlowStartMode
{
    /// <summary>由启动组的新版本驱动。</summary>
    Driven,

    /// <summary>输入全部可由静态来源确定，就绪后执行一次。</summary>
    StaticOnly,

    /// <summary>由外部激活启动，不受启动组驱动。</summary>
    External,
}