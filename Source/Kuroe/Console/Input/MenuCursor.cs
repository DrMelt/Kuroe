namespace Kuroe.Console.Input;

/// <summary>带框选择的只读判定：当前项随方向键、翻页与首末移动变化，取值与取消结果由同一处给出。</summary>
/// <param name="count">选项数，为 0 时没有当前项。</param>
internal sealed class MenuCursor(int count)
{
    /// <summary>翻一页的步长。</summary>
    public const int PageSize = 12;

    /// <summary>选项数。</summary>
    public int Count { get; } = count;

    /// <summary>当前项序号，没有选项时为 0。</summary>
    public int Index { get; private set; }

    /// <summary>是否有可选项。</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>按一次按键移动，未识别的键不改变当前项。返回是否发生了移动。</summary>
    public bool Move(MenuKey key) => Move(key, PageSize);

    /// <summary>按一次按键移动，翻页按给定页长移动。返回是否发生了移动。</summary>
    /// <param name="key">按键。</param>
    /// <param name="pageSize">一次翻页的项数，小于 1 时按 1 处理。</param>
    public bool Move(MenuKey key, int pageSize)
    {
        int before = Index;
        int step = Math.Max(1, pageSize);

        Index = key switch
        {
            MenuKey.Up => Math.Max(0, Index - 1),
            MenuKey.Down => Math.Min(Last, Index + 1),
            MenuKey.PageUp => Math.Max(0, Index - step),
            MenuKey.PageDown => Math.Min(Last, Index + step),
            MenuKey.Home => 0,
            MenuKey.End => Last,
            _ => Index,
        };

        return Index != before;
    }

    /// <summary>末项序号，没有选项时为 0。</summary>
    private int Last => Count > 0 ? Count - 1 : 0;
}

/// <summary>一次带框选择的结果：选中项与是否取消。</summary>
/// <param name="Value">取值，取消时为调用方给出的取消项。</param>
/// <param name="Canceled">是否按 Esc 取消。</param>
internal sealed record MenuChoice<T>(T Value, bool Canceled)
{
    /// <summary>选中项的结果。</summary>
    public static MenuChoice<T> Picked(T value) => new(value, false);

    /// <summary>取消的结果。</summary>
    public static MenuChoice<T> Escape(T cancel) => new(cancel, true);
}