using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.FlowDescription.Definition.Shared.Nodes;

/// <summary>一个节点类型：类型名与静态形状，由实现方建出实例挂在节点上。
/// 引擎按形状解析声明与推进执行，类型专属声明封在实例里，引擎只透传不解释。
/// 类型只描述节点形式，不承载执行器装配、输出投影与运行期对象。需要校验规则的类型另实现编译期校验契约。</summary>
public interface INodeType
{
    /// <summary>类型名，与文件里 Kind 的取值对应。</summary>
    NodeKind Kind { get; }

    /// <summary>静态形状。</summary>
    NodeTypeShape Shape { get; }

    /// <summary>类型用于取模型名的输入端口，没有时为 null。</summary>
    PortName? ModelPort => null;

    /// <summary>执行输出是否必须经执行契约交回。为假时由节点输出投影负责产出。</summary>
    bool RequiresCollectedOutputs => true;

    /// <summary>类型提供给信息查询的属性，按展示顺序。</summary>
    IReadOnlyList<NodeAttribute> Attributes => [];
}
