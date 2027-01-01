using Kuroe.FlowDescription.Compilation.Contract.NodeType;

namespace Kuroe.Host.Ability.Node.GitLab;

/// <summary>GitLab 节点描述的注册入口。</summary>
public static class GitLabNodeTypeDescriptions
{
    /// <summary>把 GitLab 节点的描述注册进注册表。</summary>
    public static void RegisterInto(INodeTypeDescriptionRegistry types) =>
        types.Register(new GitLabNodeTypeDescription());
}
