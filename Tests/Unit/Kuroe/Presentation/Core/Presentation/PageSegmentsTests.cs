using Kuroe.Presentation.Contract;
using Kuroe.Presentation;
using Xunit;

namespace Kuroe.Presentation.Tests.Presentation;

/// <summary>表现段到页面段的映射：字段与文本相邻同类元素各自合成一段，表格与树各成一段，段标题落在该段第一个结果上，
/// 元素色调换成语义色调。</summary>
public sealed class PageSegmentsTests
{
    [Fact(DisplayName = "字段与文本各自合成一段，表格与树各成一段")]
    public void FieldsAndTextGroupAndTableAndTreeStandAlone()
    {
        PresentationSection section = new(
            "执行",
            [
                new PresentationElement.Field("阶段", "成功"),
                new PresentationElement.Field("模型", "—"),
                new PresentationElement.Text(["第一行", "第二行"]),
                new PresentationElement.Table(["列"], [["值"]]),
                new PresentationElement.Tree([new PresentationNode("根")]),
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
    public void TheSectionTitleLandsOnTheFirstSegment()
    {
        PresentationSection section = new(
            "输入取值",
            [
                new PresentationElement.Field("来源", "静态"),
                new PresentationElement.Table(["列"], [["值"]]),
            ]);

        IReadOnlyList<PageSegment> segments = PageSegments.Of(section);

        Assert.Equal("输入取值", segments[0].Title);
        Assert.Null(segments[1].Title);
    }

    [Fact(DisplayName = "元素色调换成语义色调，普通色调的表格行不带行色调")]
    public void ElementTonesBecomeSemanticTones()
    {
        PresentationSection section = new(
            "段",
            [
                new PresentationElement.Text(["失败"]) { Tone = PresentationTone.Error },
                new PresentationElement.Table(["列"], [["值"]]),
                new PresentationElement.Table(["列"], [["值"]]) { Tone = PresentationTone.Warning },
            ]);

        IReadOnlyList<PageSegment> segments = PageSegments.Of(section);

        Assert.Equal(Tone.Error, Assert.IsType<PageSegment.Text>(segments[0]).Lines[0].Tone);
        Assert.Null(Assert.Single(Assert.IsType<PageSegment.Table>(segments[1]).Value.Rows).Tone);
        Assert.Equal(
            Tone.Warning,
            Assert.Single(Assert.IsType<PageSegment.Table>(segments[2]).Value.Rows).Tone);
        Assert.Equal(Tone.Success, PageSegments.ToneOf(PresentationTone.Success));
        Assert.Equal(Tone.Normal, PageSegments.ToneOf(PresentationTone.Normal));
    }

    [Fact(DisplayName = "空表现段不产生段，多个表现段按段序连接")]
    public void EmptySectionsProduceNoSegments()
    {
        Assert.Empty(PageSegments.Of(new PresentationSection("空", [])));
        Assert.Single(PageSegments.Of(
        [
            new PresentationSection("空", []),
            new PresentationSection("字段", [new PresentationElement.Field("甲", "乙")]),
        ]));
    }

    [Fact(DisplayName = "树节点保留语义色调")]
    public void TreeNodesKeepTheirTones()
    {
        PresentationSection section = new(
            "树",
            [
                new PresentationElement.Tree(
                [
                    new PresentationNode("根")
                    {
                        Tone = PresentationTone.Warning,
                        Children = [new PresentationNode("子") { Tone = PresentationTone.Error }],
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
