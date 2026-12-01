using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>容器实例标识：父实例、所属容器与实例版本。</summary>
internal sealed record MafInstanceId(MafInstanceId? Parent, string? Container, long Version)
{
    /// <summary>任务根实例。</summary>
    internal static MafInstanceId Root { get; } = new(null, null, 0);

    /// <summary>在父实例下建立子实例。</summary>
    internal MafInstanceId Child(MafNodeId container, long version) => new(this, container.Value, version);

    /// <summary>实例状态键文本。</summary>
    internal string Key =>
        Parent is { } parent && Container is { } container
            ? $"{parent.Key}/{Uri.EscapeDataString(container)}#{Version}"
            : "root";

    /// <inheritdoc/>
    public override string ToString() => Key;
}