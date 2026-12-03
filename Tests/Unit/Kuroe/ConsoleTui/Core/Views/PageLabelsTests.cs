using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.ConsoleTui.Views;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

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

    [Fact(DisplayName = "正文区首行留给页面标题且与通知区不重叠")]
    public void Body_reserves_one_row_for_the_page_title()
    {
        Assert.Equal(1, PageLabels.TitleRows);
        Assert.Equal(PageLabels.LogRows, PageLabels.ReservedRows);
    }
}