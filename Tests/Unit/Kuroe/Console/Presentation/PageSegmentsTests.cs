using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Presentation.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>表现段到页面段的映射：字段与文本相邻同类元素各自合成一段，表格与树各成一段，段标题落在该段第一个结果上，
/// 元素色调换成语义色调；页面形态注册表按流程给出的页面形态取页面构造，缺形态即报错。</summary>
public sealed class PageSegmentsTests
{
    [Fact(DisplayName = "字段与文本各自合成一段，表格与树各成一段")]
    public void Fields_and_text_group_and_table_and_tree_stand_alone()
    {
        FlowPresentationSection section = new(
            "执行",
            [
                new FlowSectionElement.Field("阶段", "成功"),
                new FlowSectionElement.Field("模型", "—"),
                new FlowSectionElement.Text(["第一行", "第二行"]),
                new FlowSectionElement.Table(["列"], [["值"]]),
                new FlowSectionElement.Tree([new FlowSectionNode("根")]),
            ]);

        IReadOnlyList<PageSegment> segments = PageSegments.Of(section);

        Assert.Equal(
            [
                typeof(PageSegment.Fields),
                typeof(PageSegment.Text),
                typeof(PageSegment.Table),
                typeof(PageSegment.Tree),
            ],
            segments.Select(segment => segment.GetType()));

        PageSegment.Fields fields = Assert.IsType<PageSegment.Fields>(segments[0]);
        Assert.Equal(["阶段：成功", "模型：—"], fields.Values.Select(field => field.Text));

        PageSegment.Text text = Assert.IsType<PageSegment.Text>(segments[1]);
        Assert.Equal(["第一行", "第二行"], text.Lines.Select(line => line.Text));
    }

    [Fact(DisplayName = "段标题落在该段第一个结果上")]
    public void The_section_title_lands_on_the_first_segment()
    {
        FlowPresentationSection section = new(
            "输入取值",
            [
                new FlowSectionElement.Field("来源", "静态"),
                new FlowSectionElement.Table(["列"], [["值"]]),
            ]);

        IReadOnlyList<PageSegment> segments = PageSegments.Of(section);

        Assert.Equal("输入取值", segments[0].Title);
        Assert.Null(segments[1].Title);
    }

    [Fact(DisplayName = "元素色调换成语义色调，普通色调的表格行不带行色调")]
    public void Element_tones_become_semantic_tones()
    {
        FlowPresentationSection section = new(
            "段",
            [
                new FlowSectionElement.Text(["失败"]) { Tone = FlowTone.Error },
                new FlowSectionElement.Table(["列"], [["值"]]),
                new FlowSectionElement.Table(["列"], [["值"]]) { Tone = FlowTone.Warning },
            ]);

        IReadOnlyList<PageSegment> segments = PageSegments.Of(section);

        Assert.Equal(Tone.Error, Assert.IsType<PageSegment.Text>(segments[0]).Lines[0].Tone);
        Assert.Null(Assert.Single(Assert.IsType<PageSegment.Table>(segments[1]).Value.Rows).Tone);
        Assert.Equal(
            Tone.Warning,
            Assert.Single(Assert.IsType<PageSegment.Table>(segments[2]).Value.Rows).Tone);
        Assert.Equal(Tone.Success, PageSegments.ToneOf(FlowTone.Success));
        Assert.Equal(Tone.Normal, PageSegments.ToneOf(FlowTone.Normal));
    }

    [Fact(DisplayName = "空表现段不产生段，多个表现段按段序连接")]
    public void Empty_sections_produce_no_segments()
    {
        Assert.Empty(PageSegments.Of(new FlowPresentationSection("空", [])));
        Assert.Single(PageSegments.Of(
        [
            new FlowPresentationSection("空", []),
            new FlowPresentationSection("字段", [new FlowSectionElement.Field("甲", "乙")]),
        ]));
    }

    [Fact(DisplayName = "页面形态注册表按流程给出的页面形态取页面构造")]
    public void The_page_shape_registry_takes_the_page_construction()
    {
        PageSegment[] segments = [new PageSegment.Text([PageLine.Plain("正文")])];
        PageChat chat = new(
            "key",
            "标题",
            [PageLine.Plain("头部")],
            [],
            [],
            new ChatComposer("输入", "提示", true, "原因", PageCommand.SendMessage));
        PageShapeRegistry shapes = PageShapeRegistry.WithBuiltInShapes().Value;

        Assert.IsType<PageViewModel.ChatPage>(
            shapes.Of(FlowPageShapes.Chat, segments, chat).Value);
        Assert.IsType<PageViewModel.BlockPage>(
            shapes.Of(FlowPageShapes.Block, segments, chat).Value);

        // 对话形态没有工作区时返回错误
        var missing = shapes.Of(FlowPageShapes.Chat, segments);
        Assert.True(missing.IsError);
        Assert.Equal(TuiErrorCodes.PageShape, missing.FirstError.Code);
    }

    [Fact(DisplayName = "树节点保留语义色调")]
    public void Tree_nodes_keep_their_tones()
    {
        FlowPresentationSection section = new(
            "树",
            [
                new FlowSectionElement.Tree(
                [
                    new FlowSectionNode("根")
                    {
                        Tone = FlowTone.Warning,
                        Children = [new FlowSectionNode("子") { Tone = FlowTone.Error }],
                    },
                ]),
            ]);

        PageSegment.Tree tree = Assert.IsType<PageSegment.Tree>(Assert.Single(PageSegments.Of(section)));

        Assert.Equal("树", tree.Title);
        Assert.Equal(3, tree.RowCount);
        Assert.Equal(Tone.Warning, Assert.Single(tree.Value.Roots).Tone);
        Assert.Equal(Tone.Error, Assert.Single(Assert.Single(tree.Value.Roots).Children).Tone);
    }
}