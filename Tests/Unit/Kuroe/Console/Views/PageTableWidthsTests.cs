using Kuroe.Console.Ports;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>表格列宽分配：期望宽度取表头与单元格的最大显示宽度，可见宽度不足时优先压缩长列，
/// 短列保持自然宽度，总宽连同列间分隔线不超出可见宽度。</summary>
public sealed class PageTableWidthsTests
{
    [Fact(DisplayName = "期望宽度取表头与单元格的最大显示宽度并限制上限")]
    public void Desired_takes_the_widest_text()
    {
        PageTableRow[] rows = [new(["短", new string('长', 120), "值"])];

        IReadOnlyList<int> widths = PageTableWidths.Desired(["列一", "列二", "列三"], rows);

        Assert.Equal([6, PageTableWidths.MaximumColumnWidth, 6], widths);
    }

    [Fact(DisplayName = "可见宽度足够时期望宽度保持不变")]
    public void Fit_keeps_desired_widths_when_they_fit()
    {
        IReadOnlyList<int> widths = PageTableWidths.Fit([10, 20, 30], 100);

        Assert.Equal([10, 20, 30], widths);
    }

    [Fact(DisplayName = "可见宽度不足时长列收缩，短列保持自然宽度")]
    public void Fit_shrinks_long_columns_and_keeps_short_ones()
    {
        IReadOnlyList<int> widths = PageTableWidths.Fit([4, 100, 4], 40);

        Assert.Equal(4, widths[0]);
        Assert.Equal(4, widths[2]);
        Assert.InRange(widths[1], PageTableWidths.MinimumColumnWidth, 99);
        Assert.True(widths.Sum() + 4 <= 40);
    }

    [Fact(DisplayName = "总宽计入列间分隔线且不超出可见宽度")]
    public void Fit_accounts_for_separators()
    {
        const int available = 60;

        IReadOnlyList<int> widths = PageTableWidths.Fit([40, 40, 40], available);

        Assert.True(widths.Sum() + 4 <= available);
    }

    [Fact(DisplayName = "可见宽度极小时各列取最小宽度")]
    public void Fit_falls_back_to_minimum_widths()
    {
        IReadOnlyList<int> widths = PageTableWidths.Fit([20, 20, 20, 20], 20);

        Assert.Equal([8, 8, 8, 8], widths);
    }
}