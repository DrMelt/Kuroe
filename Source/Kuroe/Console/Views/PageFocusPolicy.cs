using Kuroe.Console.Ports;

namespace Kuroe.Console.Views;

/// <summary>页面的初始焦点：页给出的初值优先，否则先取主内容的可聚焦块，
/// 其次取详情区的可聚焦块，退让链末位是上下文操作。判定与界面库无关。</summary>
internal static class PageFocusPolicy
{
    /// <summary>按页给出的初值与两区的可用性定出焦点落在哪一区。主内容与详情区都不可聚焦时，
    /// 退让链末位即上下文操作，因而只由前两区决定。</summary>
    /// <param name="preferred">页给出的初始焦点，没有时为空。</param>
    /// <param name="main">主内容是否有可聚焦的块。</param>
    /// <param name="detail">详情区是否有可聚焦的块。</param>
    public static PageFocus Of(PageFocus? preferred, bool main, bool detail) =>
        preferred ?? Default(main, detail);

    /// <summary>页未给出初值时的默认焦点：主内容可聚焦即取主内容，否则退到详情区，再退到上下文操作。</summary>
    /// <param name="main">主内容是否有可聚焦的块。</param>
    /// <param name="detail">详情区是否有可聚焦的块。</param>
    public static PageFocus Default(bool main, bool detail)
    {
        if (main)
        {
            return PageFocus.Main;
        }

        return detail ? PageFocus.Detail : PageFocus.Operations;
    }
}

/// <summary>清单条目的选中保持：选中只落在带动作的条目上；带稳定标识时按标识复原，否则按原索引就近取可选条目，
/// 再否则回到首个可操作条目，全只读时没有选中项。</summary>
internal static class PageSelection
{
    /// <summary>换一组条目后应选中的序号，没有可选条目时为 -1。</summary>
    /// <param name="entries">新的条目。</param>
    /// <param name="key">上一轮的稳定标识，没有时为空。</param>
    /// <param name="index">上一轮的序号。</param>
    public static int Restore(IReadOnlyList<PageEntry> entries, string? key, int index)
    {
        if (entries.Count == 0)
        {
            return -1;
        }

        if (key is { Length: > 0 })
        {
            for (int candidate = 0; candidate < entries.Count; candidate++)
            {
                if (string.Equals(entries[candidate].Key, key, StringComparison.Ordinal)
                    && Selectable(entries[candidate]))
                {
                    return candidate;
                }
            }
        }

        if (index >= 0)
        {
            int clamped = Math.Clamp(index, 0, entries.Count - 1);
            int after = Next(entries, clamped - 1);
            if (after >= 0)
            {
                return after;
            }

            return Previous(entries, clamped + 1);
        }

        return FirstActionable(entries);
    }

    /// <summary>操作列表按文案复原选中项：同一文案仍在时取它，不在时回到首项，没有操作项时为 -1。</summary>
    /// <param name="labels">本一轮的操作文案。</param>
    /// <param name="previous">上一轮选中的文案，没有时为空。</param>
    public static int Restore(IReadOnlyList<string> labels, string? previous)
    {
        if (labels.Count == 0)
        {
            return -1;
        }

        if (previous is { Length: > 0 })
        {
            for (int index = 0; index < labels.Count; index++)
            {
                if (string.Equals(labels[index], previous, StringComparison.Ordinal))
                {
                    return index;
                }
            }
        }

        return 0;
    }

    /// <summary>条目是否参与选中：只有带动作的条目可以选中。</summary>
    /// <param name="entry">条目。</param>
    public static bool Selectable(PageEntry entry) => entry.Action is not null;

    /// <summary>指定序号之后的首个可选条目，没有时返回 -1。</summary>
    /// <param name="entries">条目。</param>
    /// <param name="index">起始序号，-1 表示从首个条目起找。</param>
    public static int Next(IReadOnlyList<PageEntry> entries, int index)
    {
        for (int candidate = Math.Max(0, index + 1); candidate < entries.Count; candidate++)
        {
            if (Selectable(entries[candidate]))
            {
                return candidate;
            }
        }

        return -1;
    }

    /// <summary>指定序号之前的首个可选条目，没有时返回 -1。</summary>
    /// <param name="entries">条目。</param>
    /// <param name="index">起始序号，条目数表示从末个条目起找。</param>
    public static int Previous(IReadOnlyList<PageEntry> entries, int index)
    {
        for (int candidate = Math.Min(entries.Count - 1, index - 1); candidate >= 0; candidate--)
        {
            if (Selectable(entries[candidate]))
            {
                return candidate;
            }
        }

        return -1;
    }

    /// <summary>首个可操作条目的序号，没有可操作条目时为 -1。</summary>
    /// <param name="entries">条目。</param>
    public static int FirstActionable(IReadOnlyList<PageEntry> entries)
    {
        for (int index = 0; index < entries.Count; index++)
        {
            if (Selectable(entries[index]))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>末个可操作条目的序号，没有可操作条目时为 -1。</summary>
    /// <param name="entries">条目。</param>
    public static int LastActionable(IReadOnlyList<PageEntry> entries) => Previous(entries, entries.Count);

    /// <summary>刷新后的滚动起点：内容行数不减少时保持原位，减少时钳制到末页。
    /// 两种情况都只把上一轮的起点钳制进新的可滚动范围，行数变少时该范围的上界即末页。</summary>
    /// <param name="previousOffset">上一轮的滚动起点。</param>
    /// <param name="count">本一轮的内容行数。</param>
    /// <param name="visibleRows">可见行数。</param>
    public static int Scroll(int previousOffset, int count, int visibleRows) =>
        Math.Clamp(previousOffset, 0, Math.Max(0, count - Math.Max(0, visibleRows)));
}