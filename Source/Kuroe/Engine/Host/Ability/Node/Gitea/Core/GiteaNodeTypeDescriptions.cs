using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.Host.Ability.Gitea.Configuration;

namespace Kuroe.Host.Ability.Node.Gitea;

/// <summary>Gitea 节点描述的注册入口。</summary>
public static class GiteaNodeTypeDescriptions
{
    /// <summary>把 Gitea 节点的描述注册进注册表。已声明权限时，操作必须在权限范围内。</summary>
    public static void RegisterInto(
        INodeTypeDescriptionRegistry types,
        IReadOnlyDictionary<string, GiteaPermissionLevel>? permissions = null) =>
        types.Register(new GiteaNodeTypeDescription(permissions));
}
