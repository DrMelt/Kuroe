using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>页面模板与通知区的行数：模板页头与页脚各一行，通知区留出区块标题行并容得下全部保留行。</summary>
public sealed class PageLabelsTests
{
    [Fact(DisplayName = "页面模板页头与页脚各占一行")]
    public void The_page_template_reserves_one_row_for_path_and_hint()
    {
        Assert.Equal(1, PageTemplateView.PathRows);
        Assert.Equal(1, PageTemplateView.HintRows);
    }

    [Fact(DisplayName = "通知区留出区块标题行并容得下全部保留行")]
    public void Notice_area_holds_every_kept_line_below_its_section_title()
    {
        Assert.Equal(1, PageLabels.SectionRows);
        Assert.Equal(PageLabels.SectionRows + NoticeLogView.Capacity, PageLabels.LogRows);
    }

    [Fact(DisplayName = "通知区行数按偏好计算")]
    public void Notice_rows_follow_the_preference()
    {
        Assert.Equal(PageLabels.SectionRows + 3, PageLabels.LogRowsOf(3));
        Assert.Equal(PageLabels.LogRows, PageLabels.LogRowsOf(NoticeLogView.Capacity));
    }
}