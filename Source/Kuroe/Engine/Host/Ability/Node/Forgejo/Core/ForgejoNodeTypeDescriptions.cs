using Kuroe.FlowDescription.Compilation.Contract.NodeType;

namespace Kuroe.Host.Ability.Node.Forgejo;

/// <summary>Forgejo 节点描述的注册入口。</summary>
public static class ForgejoNodeTypeDescriptions
{
    /// <summary>把 Forgejo 节点的描述注册进注册表。</summary>
    public static void RegisterInto(INodeTypeDescriptionRegistry types) =>
        types.Register(new ForgejoNodeTypeDescription());
}
