using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.Host.Ability.GitLab.Configuration;

namespace Kuroe.Host.Ability.Node.GitLab;

/// <summary>GitLab 节点描述的注册入口。</summary>
public static class GitLabNodeTypeDescriptions
{
    /// <summary>把 GitLab 节点的描述注册进注册表。已声明权限时，操作必须在权限范围内。</summary>
    public static void RegisterInto(
        INodeTypeDescriptionRegistry types,
        IReadOnlyDictionary<string, GitLabPermissionLevel>? permissions = null) =>
        types.Register(new GitLabNodeTypeDescription(permissions));
}
