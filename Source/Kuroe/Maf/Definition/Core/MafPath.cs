namespace Kuroe.Maf.Definition;

/// <summary>MAF 目标图节点的来源路径。路径段是流程描述里的节点标签，展示路径以 / 连接，节点标识以转义后的 · 连接。</summary>
public readonly record struct MafPath(IReadOnlyList<string> Levels)
{
    private const char Segment = '·';
    private const string EscapedSegment = "\\·";
    private const string Escape = "\\";

    /// <summary>按段标签从根依次构造路径。</summary>
    public static MafPath Of(params string[] levels) => new([.. levels]);

    /// <summary>本节点在路径中的标签，空路径为空。</summary>
    public string? Label => Levels.Count > 0 ? Levels[^1] : null;

    /// <summary>所属容器的路径，根级节点为空。</summary>
    public MafPath? Parent =>
        Levels.Count > 1 ? new MafPath([.. Levels.Take(Levels.Count - 1)]) : null;

    /// <summary>/ 分隔的展示路径。</summary>
    public string Value => string.Join('/', Levels);

    /// <summary>节点标识：各段先转义再以 · 连接。</summary>
    public string Encode() => string.Join(Segment, Levels.Select(EscapeLevel));

    private static string EscapeLevel(string value) =>
        value.Replace(Escape, Escape + Escape, StringComparison.Ordinal)
            .Replace(Segment.ToString(), EscapedSegment, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override string ToString() => Value;
}