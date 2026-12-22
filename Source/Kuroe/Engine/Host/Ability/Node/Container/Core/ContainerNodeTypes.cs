using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;

namespace Kuroe.Host.Ability.Node.Container;

/// <summary>图流程内置的容器类型：类型名、静态形状与描述实例。容器组织成员并限定作用域，自身不执行，运行期对象由图流程控制建立。</summary>
public static class ContainerNodeTypes
{
    /// <summary>类型名，与流程文件里 Kind 的取值对应。</summary>
    public static NodeKind Name { get; } = new("Container");

    /// <summary>容器类型的静态形状：组织子节点，不派发执行，输入端口由引用处的 <see cref="NodeSpec.From"/> 与 <see cref="NodeSpec.Bindings"/> 绑定，输出端口经 <see cref="NodeSpec.Publish"/> 取子树成员端口。</summary>
    public static NodeTypeShape Shape { get; } = new()
    {
        Organizes = true,
        InputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
        OutputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
    };

    /// <summary>容器描述实例，图流程共用一份。</summary>
    public static INodeType Type { get; } = new ContainerNodeType();
}