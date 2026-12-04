using Kuroe.Console.Navigation;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>页面容器的行数与标题：标题按层级路径给出，通知区留出区块标题行并容得下全部保留行。</summary>
public sealed class PageLabelsTests
{
    [Fact(DisplayName = "标题取层级路径且带上入口名")]
    public void Title_follows_the_hierarchy_path()
    {
        string path = PagePath.Empty.Append(PageNames.Root).Append(PageNames.Tasks).Title;

        string title = PageLabels.TitleOf(path);

        Assert.Equal($"{PageLabels.TitlePrefix}{path}", title);
        Assert.Contains(PageNames.Tasks, title, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "通知区留出区块标题行并容得下全部保留行")]
    public void Notice_area_holds_every_kept_line_below_its_section_title()
    {
        Assert.Equal(1, PageLabels.SectionRows);
        Assert.Equal(PageLabels.SectionRows + NoticeLogView.Capacity, PageLabels.LogRows);
    }

    [Fact(DisplayName = "通知区行数按偏好计算，正文预留随之变化")]
    public void Notice_rows_follow_the_preference()
    {
        Assert.Equal(PageLabels.SectionRows + 3, PageLabels.LogRowsOf(3));
        Assert.Equal(PageLabels.LogRowsOf(0) + PageLabels.StatusRows, PageLabels.BottomRowsOf(0));
        Assert.Equal(PageLabels.BottomRows, PageLabels.BottomRowsOf(NoticeLogView.Capacity));
    }

    [Fact(DisplayName = "标题行与状态栏各占一行，底部预留通知与状态栏")]
    public void Body_and_status_bar_reserve_their_rows()
    {
        Assert.Equal(1, PageLabels.TitleRows);
        Assert.Equal(1, PageLabels.StatusRows);
        Assert.Equal(PageLabels.LogRows, PageLabels.ReservedRows);
        Assert.Equal(PageLabels.LogRows + PageLabels.StatusRows, PageLabels.BottomRows);
    }
}