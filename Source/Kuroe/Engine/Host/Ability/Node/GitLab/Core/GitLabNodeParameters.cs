using Kuroe.Host.Ability.GitLab.Client;

namespace Kuroe.Host.Ability.Node.GitLab;

/// <summary>GitLab 节点的类型专属声明。</summary>
public sealed record GitLabNodeParameters
{
    /// <summary>GitLab 操作。</summary>
    public required GitLabOperation Operation { get; init; }

    /// <summary>项目命名空间，可含多级。</summary>
    public required string Namespace { get; init; }

    /// <summary>项目名。</summary>
    public required string Project { get; init; }

    /// <summary>操作字段值，可含占位符。</summary>
    public IReadOnlyDictionary<string, string> Fields { get; init; } = new Dictionary<string, string>();

    /// <summary>字段占位符到输入端口的映射。</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>();
}
