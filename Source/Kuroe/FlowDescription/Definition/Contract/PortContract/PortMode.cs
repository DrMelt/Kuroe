using Kuroe.FlowDescription.Definition.Contract.Node;

namespace Kuroe.FlowDescription.Definition.Contract.PortContract;

/// <summary>端口模式：普通动态、触发动态或常量。模式互斥，由端口类型的注册声明支持范围。</summary>
public enum PortMode
{
    /// <summary>普通动态端口。</summary>
    Plain,

    /// <summary>触发动态端口，交回时携带触发值，供下游承载触发的输入门控启动组。</summary>
    Trigger,

    /// <summary>常量端口，任务内只确定一次值，只供下游 <see cref="NodeSpec.Bindings"/> 读取。</summary>
    Constant,
}
