using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>操作列宽度按可用宽度收敛：宽度足够时并排显示且不超过偏好宽度，
/// 宽度不足时收起为覆盖层，主内容保底可读宽度不被裁剪。</summary>
public sealed class OperationsLayoutTests
{
    [Fact(DisplayName = "宽度足够时并排显示，列宽不超过偏好宽度")]
    public void Wide_screens_show_the_column_side_by_side()
    {
        Assert.Equal(new OperationsColumn(false, OperationsLayout.PreferredWidth), OperationsLayout.Of(100));
        Assert.Equal(new OperationsColumn(false, 30), OperationsLayout.Of(70));
    }

    [Fact(DisplayName = "可用宽度不足时收起为覆盖层")]
    public void Narrow_screens_collapse_the_column()
    {
        Assert.True(OperationsLayout.Of(0).Collapsed);
        Assert.True(OperationsLayout.Of(OperationsLayout.MainMinimumWidth).Collapsed);
        Assert.True(OperationsLayout.Of(OperationsLayout.MainMinimumWidth + OperationsLayout.MinimumWidth - 1).Collapsed);
        Assert.Equal(new OperationsColumn(true, 0), OperationsColumn.Hidden);
    }

    [Fact(DisplayName = "并排显示时主内容保底可读宽度不被裁剪")]
    public void The_main_region_keeps_its_minimum_width()
    {
        foreach (int available in new[] { 56, 60, 70, 80, 120 })
        {
            OperationsColumn column = OperationsLayout.Of(available);

            Assert.False(column.Collapsed);
            Assert.True(available - column.Width >= OperationsLayout.MainMinimumWidth);
        }
    }
}