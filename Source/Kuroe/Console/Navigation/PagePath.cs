namespace Kuroe.Console.Navigation;

/// <summary>页面路径的一段：页面标识与页名。标识用于内容来源定位与测试比较，页名用于标题。</summary>
/// <param name="Key">页面标识。</param>
/// <param name="Name">页面名。</param>
internal sealed record PagePathSegment(string Key, string Name);

/// <summary>页面在层级中的位置：从主菜单起的各级页面标识与页名，标题按页名以 › 连接。</summary>
internal sealed class PagePath
{
    /// <summary>路径分隔记号。</summary>
    public const string Separator = " › ";

    private readonly List<PagePathSegment> _segments;

    private PagePath(List<PagePathSegment> segments) => _segments = segments;

    /// <summary>空路径，表示还没有进入任何页面。</summary>
    public static PagePath Empty => new([]);

    /// <summary>各级页面，自顶向下。</summary>
    public IReadOnlyList<PagePathSegment> Segments => _segments;

    /// <summary>各级页面标识，自顶向下。</summary>
    public IReadOnlyList<string> Keys => [.. _segments.Select(segment => segment.Key)];

    /// <summary>各级页面名，自顶向下。</summary>
    public IReadOnlyList<string> Names => [.. _segments.Select(segment => segment.Name)];

    /// <summary>层级标题，按页名连接。</summary>
    public string Title => string.Join(Separator, _segments.Select(segment => segment.Name));

    /// <summary>末级页面名，空路径时为空串。</summary>
    public string Leaf => _segments.Count == 0 ? string.Empty : _segments[^1].Name;

    /// <summary>页面标识，用 / 连接标识，用于内容来源与测试比较。</summary>
    public string Key => string.Join('/', _segments.Select(segment => segment.Key));

    /// <summary>在最深处追加一级，标识与页名取同一个名字。</summary>
    /// <param name="name">页面名。</param>
    public PagePath Append(string name) => Append(new PagePathSegment(name, name));

    /// <summary>在最深处追加一级。</summary>
    /// <param name="segment">页面标识与页名。</param>
    public PagePath Append(PagePathSegment segment)
    {
        List<PagePathSegment> next = [.. _segments, segment];

        return new PagePath(next);
    }

    /// <summary>去掉最末一级，已在顶端时保持不变。</summary>
    public PagePath Parent() =>
        _segments.Count == 0 ? this : new PagePath([.. _segments.Take(_segments.Count - 1)]);

    /// <inheritdoc/>
    public override string ToString() => Title;
}