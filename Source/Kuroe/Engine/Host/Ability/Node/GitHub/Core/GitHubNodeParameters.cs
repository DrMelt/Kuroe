using Kuroe.Host.Ability.GitHub.Client;

namespace Kuroe.Host.Ability.Node.GitHub;

/// <summary>GitHub 节点的类型专属声明。</summary>
public sealed record GitHubNodeParameters
{
    /// <summary>GitHub 操作。</summary>
    public required GitHubOperation Operation { get; init; }

    /// <summary>仓库拥有者。</summary>
    public required string Owner { get; init; }

    /// <summary>仓库名。</summary>
    public required string Repository { get; init; }

    /// <summary>安装标识，省略时使用配置默认安装。</summary>
    public long? InstallationId { get; init; }

    /// <summary>操作字段值，可含占位符。</summary>
    public IReadOnlyDictionary<string, string> Fields { get; init; } = new Dictionary<string, string>();

    /// <summary>字段占位符到输入端口的映射。</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>();
}
