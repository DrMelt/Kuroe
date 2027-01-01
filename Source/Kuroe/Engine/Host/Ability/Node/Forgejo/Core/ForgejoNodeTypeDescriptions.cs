using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.Host.Ability.Forgejo.Configuration;

namespace Kuroe.Host.Ability.Node.Forgejo;

/// <summary>Forgejo 节点描述的注册入口。</summary>
public static class ForgejoNodeTypeDescriptions
{
    /// <summary>把 Forgejo 节点的描述注册进注册表。已声明权限时，操作必须在权限范围内。</summary>
    public static void RegisterInto(
        INodeTypeDescriptionRegistry types,
        IReadOnlyDictionary<string, ForgejoPermissionLevel>? permissions = null) =>
        types.Register(new ForgejoNodeTypeDescription(permissions));
}
