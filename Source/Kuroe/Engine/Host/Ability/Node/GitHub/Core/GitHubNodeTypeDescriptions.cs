using Kuroe.FlowDescription.Compilation.Contract.NodeType;

namespace Kuroe.Host.Ability.Node.GitHub;

/// <summary>GitHub 节点描述的注册入口。</summary>
public static class GitHubNodeTypeDescriptions
{
    /// <summary>把 GitHub 节点的描述注册进注册表。</summary>
    public static void RegisterInto(INodeTypeDescriptionRegistry types) =>
        types.Register(new GitHubNodeTypeDescription());
}
