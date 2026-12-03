using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>容器实例标识：父实例、所属容器与实例版本。</summary>
internal sealed record MafInstanceId(
    MafInstanceId? Parent,
    MafNodeId? Container,
    PublicationRevision Version)
{
    /// <summary>任务根实例。</summary>
    internal static MafInstanceId Root { get; } = new(null, null, PublicationRevision.None);

    /// <summary>在父实例下建立子实例。</summary>
    internal MafInstanceId Child(MafNodeId container, PublicationRevision version) => new(this, container, version);

    /// <summary>实例状态键文本。</summary>
    internal string Key =>
        Parent is { } parent && Container is { } container
            ? $"{parent.Key}/{Uri.EscapeDataString(container.Value)}#{Version.Value}"
            : "root";

    /// <inheritdoc/>
    public override string ToString() => Key;
}