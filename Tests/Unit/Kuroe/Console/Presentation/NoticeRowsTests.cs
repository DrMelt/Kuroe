using Kuroe.Console.Presentation;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>通知区可见行：刚冲刷的一行始终落在可见区内，行数不超过可见行数时从头画起。</summary>
public sealed class NoticeRowsTests
{
    [Fact(DisplayName = "保留行数与可见行数对齐时从头画起")]
    public void First_visible_is_zero_when_all_rows_fit()
    {
        Assert.Equal(0, NoticeRows.FirstVisible(NoticeRows.Capacity, NoticeRows.Capacity));
        Assert.Equal(0, NoticeRows.FirstVisible(3, NoticeRows.Capacity));
        Assert.Equal(0, NoticeRows.FirstVisible(0, NoticeRows.Capacity));
    }

    [Fact(DisplayName = "可见行数不足时与末行对齐，最早的行先让出")]
    public void First_visible_aligns_with_the_last_row()
    {
        Assert.Equal(3, NoticeRows.FirstVisible(NoticeRows.Capacity, 3));
        Assert.Equal(5, NoticeRows.FirstVisible(NoticeRows.Capacity, 1));
        Assert.Equal(2, NoticeRows.FirstVisible(5, 3));
    }

    [Fact(DisplayName = "刚冲刷的一行始终在可见范围内")]
    public void Latest_line_stays_visible()
    {
        for (int rows = 1; rows <= NoticeRows.Capacity; rows++)
        {
            int first = NoticeRows.FirstVisible(NoticeRows.Capacity, rows);

            Assert.True(first + rows >= NoticeRows.Capacity);
        }
    }
}