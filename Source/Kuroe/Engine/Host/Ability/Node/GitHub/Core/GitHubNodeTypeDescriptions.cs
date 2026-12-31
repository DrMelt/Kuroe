using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.Host.Ability.GitHub.Configuration;

namespace Kuroe.Host.Ability.Node.GitHub;

/// <summary>GitHub 节点描述的注册入口。</summary>
public static class GitHubNodeTypeDescriptions
{
    /// <summary>把 GitHub 节点的描述注册进注册表。已声明权限时，操作必须在权限范围内。</summary>
    public static void RegisterInto(
        INodeTypeDescriptionRegistry types,
        IReadOnlyDictionary<string, GitHubPermissionLevel>? permissions = null) =>
        types.Register(new GitHubNodeTypeDescription(permissions));
}
