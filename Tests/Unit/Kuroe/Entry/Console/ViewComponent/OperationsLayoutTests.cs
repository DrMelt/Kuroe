using Kuroe.Console.ViewComponent;
using Xunit;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>操作列宽度按可用宽度收敛：宽度足够时并排显示且不超过偏好宽度，
/// 宽度不足时收起为覆盖层，正文保底可读宽度不被裁剪。</summary>
public sealed class OperationsLayoutTests
{
    [Fact(DisplayName = "宽度足够时并排显示，列宽不超过偏好宽度")]
    public void WideScreensShowTheColumnSideBySide()
    {
        Assert.Equal(new OperationsColumn(false, OperationsLayout.PreferredWidth), OperationsLayout.Of(100));
        Assert.Equal(new OperationsColumn(false, 30), OperationsLayout.Of(70));
    }

    [Fact(DisplayName = "可用宽度不足时收起为覆盖层")]
    public void NarrowScreensCollapseTheColumn()
    {
        Assert.True(OperationsLayout.Of(0).Collapsed);
        Assert.True(OperationsLayout.Of(OperationsLayout.MainMinimumWidth).Collapsed);
        Assert.True(OperationsLayout.Of(OperationsLayout.MainMinimumWidth + OperationsLayout.MinimumWidth - 1).Collapsed);
        Assert.Equal(new OperationsColumn(true, 0), OperationsColumn.Hidden);
    }

    [Fact(DisplayName = "并排显示时正文保底可读宽度不被裁剪")]
    public void TheMainRegionKeepsItsMinimumWidth()
    {
        foreach (int available in new[] { 56, 60, 70, 80, 120 })
        {
            OperationsColumn column = OperationsLayout.Of(available);

            Assert.False(column.Collapsed);
            Assert.True(available - column.Width >= OperationsLayout.MainMinimumWidth);
        }
    }
}
