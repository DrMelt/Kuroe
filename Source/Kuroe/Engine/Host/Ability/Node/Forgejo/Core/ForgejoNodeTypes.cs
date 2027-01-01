using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;

namespace Kuroe.Host.Ability.Node.Forgejo;

/// <summary>Forgejo 节点类型的对外入口：类型名、静态形状与实例建立。</summary>
public static class ForgejoNodeTypes
{
    /// <summary>类型名，与流程文件里 Kind 的取值对应。</summary>
    public static NodeKind Name { get; } = new("Forgejo");

    /// <summary>Forgejo 节点的静态形状：派发执行，文本输入是操作字段，输出是 API 返回内容。</summary>
    public static NodeTypeShape Shape { get; } = new()
    {
        DispatchesExecutions = true,
        InputTypes = [PortTypes.Text, PortTypes.Signal],
        OutputTypes = [PortTypes.Text],
    };

    /// <summary>按类型专属声明建出类型实例。</summary>
    public static INodeType Create(ForgejoNodeParameters parameters) => new ForgejoNodeType(parameters);
}
