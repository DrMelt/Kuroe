using Kuroe.Host.Ability.Forgejo.Client;

namespace Kuroe.Host.Ability.Node.Forgejo;

/// <summary>Forgejo 节点的类型专属声明。</summary>
public sealed record ForgejoNodeParameters
{
    /// <summary>Forgejo 操作。</summary>
    public required ForgejoOperation Operation { get; init; }

    /// <summary>仓库拥有者。</summary>
    public required string Owner { get; init; }

    /// <summary>仓库名。</summary>
    public required string Repository { get; init; }

    /// <summary>操作字段值，可含占位符。</summary>
    public IReadOnlyDictionary<string, string> Fields { get; init; } = new Dictionary<string, string>();

    /// <summary>字段占位符到输入端口的映射。</summary>
    public IReadOnlyDictionary<string, string> Variables { get; init; } = new Dictionary<string, string>();
}
