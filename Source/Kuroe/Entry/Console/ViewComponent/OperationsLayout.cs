namespace Kuroe.Console.ViewComponent;

/// <summary>操作列的落位：并排显示时的列宽，或收起的覆盖层状态。</summary>
/// <param name="Collapsed">是否收起为覆盖层。</param>
/// <param name="Width">并排显示时的列宽，收起时为 0。</param>
internal sealed record OperationsColumn(bool Collapsed, int Width)
{
    /// <summary>收起为覆盖层。</summary>
    public static OperationsColumn Hidden { get; } = new(true, 0);
}

/// <summary>操作列宽度按可用宽度收敛：可用宽度不足时收起为覆盖层，正文保底可读宽度不被裁剪。
/// 判定与计算是纯函数，布局期按实际可用宽度取用，不在绘制期按常量假设。</summary>
internal static class OperationsLayout
{
    /// <summary>操作列的偏好宽度。</summary>
    public const int PreferredWidth = 34;

    /// <summary>操作列可收窄到的最小宽度。</summary>
    public const int MinimumWidth = 16;

    /// <summary>正文的保底可读宽度。</summary>
    public const int MainMinimumWidth = 40;

    /// <summary>按可用宽度给出操作列的落位。</summary>
    /// <param name="available">可用于正文与操作列的列数。</param>
    public static OperationsColumn Of(int available)
    {
        if (available <= 0)
        {
            return OperationsColumn.Hidden;
        }

        int room = available - MainMinimumWidth;
        if (room < MinimumWidth)
        {
            return OperationsColumn.Hidden;
        }

        return new OperationsColumn(false, Math.Min(PreferredWidth, room));
    }
}
