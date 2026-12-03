namespace Kuroe.ConsoleTui.Navigation;

/// <summary>页面在层级中的位置：从主菜单起的各级页面名，标题按 › 连接。</summary>
internal sealed class PagePath
{
    /// <summary>路径分隔记号。</summary>
    public const string Separator = " › ";

    private readonly List<string> _segments;

    private PagePath(List<string> segments) => _segments = segments;

    /// <summary>空路径，表示还没有进入任何页面。</summary>
    public static PagePath Empty => new([]);

    /// <summary>各级页面名，自顶向下。</summary>
    public IReadOnlyList<string> Segments => _segments;

    /// <summary>层级标题。</summary>
    public string Title => string.Join(Separator, _segments);

    /// <summary>末级页面名，空路径时为空串。</summary>
    public string Leaf => _segments.Count == 0 ? string.Empty : _segments[^1];

    /// <summary>在最深处追加一级。</summary>
    public PagePath Append(string name)
    {
        List<string> next = [.. _segments, name];

        return new PagePath(next);
    }

    /// <summary>去掉最末一级，已在顶端时保持不变。</summary>
    public PagePath Parent() =>
        _segments.Count == 0 ? this : new PagePath([.. _segments.Take(_segments.Count - 1)]);

    /// <summary>页面标识，用于内容来源与测试比较。</summary>
    public string Key => string.Join('/', _segments);

    /// <inheritdoc/>
    public override string ToString() => Title;
}