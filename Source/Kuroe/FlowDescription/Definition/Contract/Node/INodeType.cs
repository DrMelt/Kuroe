using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Definition.Contract.Node;

/// <summary>一个节点类型：类型名与静态形状，由实现方建出实例挂在节点上。
/// 引擎按形状解析声明与推进执行，类型专属声明封在实例里，引擎只透传不解释。
/// 类型只描述节点形式与端口产出方，不承载执行器装配与运行期对象。需要校验规则的类型另实现编译期校验契约。</summary>
public interface INodeType
{
    /// <summary>类型名，与文件里 Kind 的取值对应。</summary>
    NodeKind Kind { get; }

    /// <summary>静态形状。</summary>
    NodeTypeShape Shape { get; }

    /// <summary>类型用于取模型名的输入端口，没有时为 null。</summary>
    PortName? ModelPort => null;

    /// <summary>输出端口的产出方。类型必须显式决定哪些端口由执行器产出。</summary>
    NodeOutputOrigin OutputOrigin(Port port) => NodeOutputOrigin.Contract;

    /// <summary>类型提供给信息查询的属性，按展示顺序。</summary>
    IReadOnlyList<NodeAttributeEntry> Attributes => [];
}
