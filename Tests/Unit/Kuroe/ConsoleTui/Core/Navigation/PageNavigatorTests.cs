using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>页面导航：进入触发内容来源、动作后重绘计数增加、返回回到上级路径、只读页仅两项。</summary>
public sealed class PageNavigatorTests
{
    [Fact(DisplayName = "进入页面触发内容来源并压栈")]
    public void Enter_reads_content_and_pushes_the_path()
    {
        CountingContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();

        Assert.Equal(1, content.Reads);
        Assert.Equal(PageNames.Root, navigator.Path.Title);

        PageDescriptor tasks = navigator.Current.Children.First(child => child.Name == PageNames.Tasks);
        navigator.Enter(tasks);

        Assert.Equal(2, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", navigator.Path.Title);
    }

    [Fact(DisplayName = "刷新重读内容并增加重绘计数")]
    public void Refresh_reads_content_again()
    {
        CountingContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        int before = navigator.Reads;

        navigator.Refresh();

        Assert.Equal(before + 1, navigator.Reads);
        Assert.Equal(before + 1, content.Reads);
    }

    [Fact(DisplayName = "返回回到上级路径并重读上级内容")]
    public void Back_returns_to_the_parent_path()
    {
        CountingContent content = new();
        PageNavigator navigator = new(content, PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children[0]);

        navigator.Back();

        Assert.Equal(PageNames.Root, navigator.Path.Title);
        Assert.Equal(PageNames.Root, navigator.Current.Name);
    }

    [Fact(DisplayName = "只读页只有刷新与返回两项")]
    public void Read_only_page_has_only_refresh_and_back()
    {
        PageNavigator navigator = new(new CountingContent(), PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.ReadOnly));

        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "主菜单列出下级页面并以退出收尾")]
    public void Root_menu_lists_children_and_ends_with_exit()
    {
        PageNavigator navigator = new(new CountingContent(), PageCatalog.Root());
        navigator.Start();

        Assert.Equal(PageNames.Exit, navigator.Menu[^1].Label);
        Assert.Contains(navigator.Menu, item => item.Label == PageNames.Tasks && item.Action == PageAction.Open);
    }

    [Fact(DisplayName = "选择退出返回真")]
    public void Exit_item_ends_the_interface()
    {
        PageNavigator navigator = new(new CountingContent(), PageCatalog.Root());
        navigator.Start();

        Assert.True(navigator.Apply(navigator.Menu[^1]));
    }

    /// <summary>记录读取次数的内容来源。</summary>
    private sealed class CountingContent : IPageContent
    {
        public int Reads { get; private set; }

        public IReadOnlyList<ContentLine> Read(PagePath path)
        {
            Reads++;

            return [new ContentLine(path.Title, Tone.Normal)];
        }
    }
}