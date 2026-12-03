using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Notices;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Xunit;

namespace Kuroe.ConsoleTui.Tests.Navigation;

/// <summary>页面的一次轮次：给出菜单、推进导航、重绘并按到达顺序逐行冲刷通知，全部以输入序列替身驱动。</summary>
public sealed class PageLoopTests
{
    [Fact(DisplayName = "选中下级页面即进入并重绘")]
    public void Picking_a_child_page_enters_it_and_redraws()
    {
        RecordingOutput output = new();
        CountingContent content = new();
        ScriptedInteraction interaction = new(ChildIndex(PageNames.Tasks));
        PageLoop loop = new(content, interaction, new NoticeQueue(output));
        loop.Start();
        int redraws = 0;
        int readsBefore = content.Reads;

        bool exit = loop.Step(() => redraws++);

        Assert.False(exit);
        Assert.Equal(1, redraws);
        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal($"{PageNames.Root}{PagePath.Separator}{PageNames.Tasks}", loop.Navigator.Path.Title);
    }

    [Fact(DisplayName = "取消在非主菜单等同返回上级并重绘上级标题")]
    public void Cancel_outside_the_root_returns_to_the_parent()
    {
        RecordingOutput output = new();
        CountingContent content = new();
        ScriptedInteraction interaction = new();
        PageLoop loop = new(content, interaction, new NoticeQueue(output));
        loop.Start();
        loop.Navigator.Enter(loop.Navigator.Current.Children[0]);
        int redraws = 0;
        string? redrawnTitle = null;

        bool exit = loop.Step(() =>
        {
            redraws++;
            redrawnTitle = loop.Navigator.Path.Title;
        });

        Assert.False(exit);
        Assert.Equal(PageNames.Root, loop.Navigator.Current.Name);
        Assert.Equal(1, redraws);
        Assert.Equal(PageNames.Root, redrawnTitle);
    }

    [Fact(DisplayName = "取消在主菜单即退出且不重绘")]
    public void Cancel_at_the_root_exits_without_redrawing()
    {
        RecordingOutput output = new();
        PageLoop loop = new(new CountingContent(), new ScriptedInteraction(), new NoticeQueue(output));
        loop.Start();
        int redraws = 0;

        Assert.True(loop.Step(() => redraws++));
        Assert.Equal(0, redraws);
    }

    [Fact(DisplayName = "刷新动作后重绘并保持标题不变")]
    public void Refresh_redraws_and_keeps_the_title()
    {
        RecordingOutput output = new();
        CountingContent content = new();
        ScriptedInteraction interaction = new(RefreshIndex());
        PageLoop loop = new(content, interaction, new NoticeQueue(output));
        loop.Start();
        int redraws = 0;
        int readsBefore = content.Reads;

        bool exit = loop.Step(() => redraws++);

        Assert.False(exit);
        Assert.Equal(1, redraws);
        Assert.Equal(readsBefore + 1, content.Reads);
        Assert.Equal(PageNames.Root, loop.Navigator.Path.Title);
    }

    [Fact(DisplayName = "每轮只冲刷一行通知，其余按到达顺序留到后续轮次")]
    public void Step_flushes_one_notice_per_round_in_arrival_order()
    {
        RecordingOutput output = new();
        NoticeQueue notices = new(output);
        notices.Enqueue(new Notice("第一条", Tone.Hint));
        notices.Enqueue(new Notice("第二条", Tone.Warning));
        notices.Enqueue(new Notice("第三条", Tone.Error));
        PageLoop loop = new(
            new CountingContent(),
            new ScriptedInteraction(RefreshIndex(), RefreshIndex(), RefreshIndex()),
            notices);
        loop.Start();

        loop.Step(() => { });
        Assert.Equal(["第一条"], output.Lines.Select(line => line.Text));
        Assert.Equal(2, notices.Pending);

        loop.Step(() => { });
        Assert.Equal(["第一条", "第二条"], output.Lines.Select(line => line.Text));
        Assert.Equal(1, notices.Pending);

        loop.Step(() => { });
        Assert.Equal(["第一条", "第二条", "第三条"], output.Lines.Select(line => line.Text));
        Assert.Equal(0, notices.Pending);
    }

    [Fact(DisplayName = "队列为空时轮次不写出通知")]
    public void Step_without_queued_notices_writes_nothing()
    {
        RecordingOutput output = new();
        NoticeQueue notices = new(output);
        PageLoop loop = new(new CountingContent(), new ScriptedInteraction(RefreshIndex()), notices);
        loop.Start();

        loop.Step(() => { });

        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "退出前冲刷剩余通知")]
    public void Drain_flushes_the_remaining_notices()
    {
        RecordingOutput output = new();
        NoticeQueue notices = new(output);
        notices.Enqueue(new Notice("第一条", Tone.Hint));
        notices.Enqueue(new Notice("第二条", Tone.Error));
        PageLoop loop = new(new CountingContent(), new ScriptedInteraction(), notices);
        loop.Start();

        Assert.True(loop.Step(() => { }));
        loop.Drain();

        Assert.Equal(0, notices.Pending);
        Assert.Equal(["第一条", "第二条"], output.Lines.Select(line => line.Text));
    }

    /// <summary>主菜单里某个下级页面的菜单序号。</summary>
    private static int ChildIndex(string name)
    {
        PageDescriptor root = PageCatalog.Root();

        return root.Children.ToList().FindIndex(child => child.Name == name);
    }

    /// <summary>主菜单里刷新项的菜单序号。</summary>
    private static int RefreshIndex() =>
        PageMenu.Of(PageCatalog.Root()).ToList().FindIndex(item => item.Action == PageAction.Refresh);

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