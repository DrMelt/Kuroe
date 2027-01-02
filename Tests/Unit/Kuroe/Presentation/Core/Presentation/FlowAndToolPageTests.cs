using ErrorOr;
using Kuroe.Presentation.Contract;
using Kuroe.Application.Model;

using Xunit;

namespace Kuroe.Presentation.Tests.Presentation;

/// <summary>流程与工具两页的呈现：流程页列出流程库及规模并可进入详情，详情给出字段、开始端口与节点树；
/// 工具页给出只读树，按路径分段成层，没有工具时给出来源提示。全程以端口替身驱动。</summary>
public sealed class FlowAndToolPageTests
{
    private static readonly StartupSummary Summary = new("示例模型", 1, 1, 1, 1);

    [Fact(DisplayName = "流程页列出流程库及规模，下级页为各流程详情")]
    public void FlowPageListsEveryTemplateAndItsSize()
    {
        StubFlowTemplates flows = new(
            Template("默认", "graph"),
            Template("默认", "maf"),
            Template("另一条", "graph"));

        PageDocument view = Content(flows: flows).Read(FlowsPath());

        Assert.Contains(PageViews.Texts(view), line => line.Text == "流程：2 条，实现 3 个");
        Assert.Contains(PageViews.Entries(view), entry => entry.Text.Contains("默认", StringComparison.Ordinal));
        Assert.Equal([PageCommand.ImportFlow], view.Commands);
        Assert.Equal(3, view.Children.Count);
        Assert.Equal(
            view.Children.Select(child => child.Key),
            PageViews.OpenTargets(PageViews.Entries(view)));
        Assert.Equal(PageKeys.Flow("默认", "graph"), view.Children[0].Key);
        Assert.Equal("默认 · 图流程", view.Children[0].Name);
    }

    [Fact(DisplayName = "流程库为空时给一行提示，命令照旧给出")]
    public void EmptyFlowLibraryStatesItAndKeepsTheCommand()
    {
        PageDocument view = Content().Read(FlowsPath());

        Assert.Equal(FlowLines.Empty, Assert.Single(PageViews.Texts(view)).Text);
        Assert.Equal([PageCommand.ImportFlow], view.Commands);
        Assert.Empty(view.Children);
    }

    [Fact(DisplayName = "流程详情的字段与开始端口在正文前部，节点树随后，只读呈现")]
    public void FlowDetailGivesTheFieldsAndTheTree()
    {
        PageDocument view = Content(flows: new StubFlowTemplates(Template("默认", "graph")))
            .Read(FlowsPath().Append(PageKeys.Flow("默认", "graph")));

        IReadOnlyList<PageSegment> segments = PageViews.Segments(view);
        Assert.Equal(
            [typeof(PageSegment.Fields), typeof(PageSegment.Tree)],
            segments.Take(2).Select(segment => segment.GetType()));
        Assert.Contains(segments, segment => segment is PageSegment.Table);
        IReadOnlyList<PageField> fields = PageViews.Fields(view);
        Assert.Contains(fields, field => field.Text == "流程：默认");
        Assert.Contains(fields, field => field.Text == "引擎：图流程");
        Assert.Contains(fields, field => field.Text == "执行节点：1");
        Assert.Contains(fields, field => field.Text.StartsWith("开始端口：目标", StringComparison.Ordinal));
        Assert.Contains(PageViews.TreeTexts(view), text => text.Contains("节点甲", StringComparison.Ordinal));
        Assert.Equal("默认 · 图流程", view.Name);
        Assert.Empty(view.Commands);
    }

    [Fact(DisplayName = "流程名与实现对不上时给未接入提示")]
    public void UnknownFlowDetailsSaySo()
    {
        PageDocument view = Content(flows: new StubFlowTemplates(Template("默认", "graph")))
            .Read(FlowsPath().Append(PageKeys.Flow("另一条", "graph")));

        Assert.Equal(PageNames.Missing, Assert.Single(PageViews.Texts(view)).Text);
    }

    [Fact(DisplayName = "工具页只给规模文本与标准树，树按路径分段成层，叶节点给出函数名、说明与参数")]
    public void ToolPageLaysOutTheTreeByPathSegments()
    {
        StubToolCatalog tools = new(
            new ToolCatalogEntry("file/read", "read", "读取文件", "路径*", null),
            new ToolCatalogEntry("file/write", "write", "写入文件", "内容*", "{{content}}"),
            new ToolCatalogEntry("git/read", "read", "读取仓库", string.Empty, null));

        PageDocument view = Content(tools: tools).Read(ToolsPath());

        IReadOnlyList<PageSegment> segments = PageViews.Segments(view);
        Assert.Equal(
            [typeof(PageSegment.Text), typeof(PageSegment.Tree)],
            segments.Select(segment => segment.GetType()));
        Assert.Equal("工具 3 个", PageViews.Texts(view)[0].Text);
        Assert.Empty(view.Commands);
        Assert.Equal(PageNames.Tools, view.Name);
        PageTree tree = Assert.IsType<PageSegment.Tree>(segments[^1]).Value;
        Assert.Equal(["file", "git"], tree.Roots.Select(root => root.Text));
        Assert.Equal(
            ["read", "write"],
            tree.Roots[0].Children.Select(child => child.Text.Split(" · ")[0]));
        Assert.Equal(
            "write · 写入文件 · 模板 {{content}} · 参数 内容*",
            tree.Roots[0].Children[1].Text);
    }

    [Fact(DisplayName = "同一前缀只建一个分支")]
    public void ASharedPrefixBecomesOneBranch()
    {
        StubToolCatalog tools = new(
            new ToolCatalogEntry("file/read", "read", "读取文件", string.Empty, null),
            new ToolCatalogEntry("file/write", "write", "写入文件", string.Empty, null));

        PageDocument view = Content(tools: tools).Read(ToolsPath());

        Assert.Single(PageViews.TreeTexts(view), text => text == "file");
    }

    [Fact(DisplayName = "没有可用工具时只给来源提示的文本块")]
    public void EmptyToolTreeStatesTheReason()
    {
        PageDocument view = Content().Read(ToolsPath());

        Assert.Equal(ToolLines.Empty, Assert.Single(PageViews.Texts(view)).Text);
        Assert.IsType<PageSegment.Text>(Assert.Single(PageViews.Segments(view)));
    }

    [Fact(DisplayName = "工具页读不到工具时写错误行而不当空表")]
    public void ToolPageReadFailureReportsTheError()
    {
        PageSource content = new(FailingClient.Of(new FailingClientPorts
        {
            ToolsErrors = [Error.Failure("Stub.Tools", "工具表不可用。")],
        }));

        PageDocument view = content.Read(ToolsPath());

        Assert.Contains(PageViews.Texts(view), line => line is { Tone: Tone.Error } && line.Text.Contains("工具表不可用。", StringComparison.Ordinal));
        Assert.DoesNotContain(PageViews.Texts(view), line => line.Text == ToolLines.Empty);
    }

    [Fact(DisplayName = "流程详情读不到流程库时写错误行而不当未接入")]
    public void FlowDetailReadFailureReportsTheError()
    {
        PageSource content = new(FailingClient.Of(new FailingClientPorts
        {
            FlowsErrors = [Error.Failure("Stub.Flows", "流程库不可用。")],
        }));

        PageDocument view = content.Read(FlowsPath().Append(PageKeys.Flow("默认", "graph")));

        Assert.Contains(PageViews.Texts(view), line => line is { Tone: Tone.Error } && line.Text.Contains("流程库不可用。", StringComparison.Ordinal));
        Assert.DoesNotContain(PageViews.Texts(view), line => line.Text == PageNames.Missing);
    }

    [Fact(DisplayName = "经导航从主菜单进流程列表、流程详情并返回，逐级标题与菜单按页给出")]
    public void NavigationWalksIntoFlowsAndBack()
    {
        PageNavigator navigator = new(Content(flows: new StubFlowTemplates(Template("默认", "graph"))), PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Flows));

        // 下级页在前，随后是刷新、该页命令与返回
        Assert.Equal(
            [PageNames.Refresh, CommandLabels.ImportFlow, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        navigator.Enter(navigator.Children.First(child => child.Name == "默认 · 图流程"));

        Assert.Equal(
            [PageNames.Root, PageNames.Flows, PageKeys.Flow("默认", "graph")],
            navigator.Path.Keys);
        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));

        navigator.Back();

        Assert.Equal([PageNames.Root, PageNames.Flows], navigator.Path.Keys);
        Assert.Equal("流程：1 条，实现 1 个", PageViews.Texts(navigator.Document!)[0].Text);
    }

    [Fact(DisplayName = "工具页是只读页，菜单只有刷新与返回")]
    public void ToolPageIsReadOnly()
    {
        PageNavigator navigator = new(Content(tools: new StubToolCatalog()), PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Tools));

        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "进入流程列表即重新读取流程库")]
    public void ReadingTheFlowListReloadsTheLibrary()
    {
        StubFlowLibrary library = new();

        Content(flows: new StubFlowTemplates(Template("默认", "graph")), library: library).Read(FlowsPath());

        Assert.Equal(["reload"], library.Calls);
    }

    [Fact(DisplayName = "重新读取流程库失败时先给错误行，已装配的流程照常列出")]
    public void AFailedReloadReportsTheErrorBeforeTheList()
    {
        StubFlowLibrary library = new();
        library.ReloadResults.Enqueue([Error.Validation(FlowErrorCodes.FlowInvalidPath, "路径非法。")]);

        PageDocument view = Content(flows: new StubFlowTemplates(Template("默认", "graph")), library: library)
            .Read(FlowsPath());

        Assert.Equal(Tone.Error, PageViews.Texts(view)[0].Tone);
        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("默认", StringComparison.Ordinal));
        Assert.Equal([PageCommand.ImportFlow], view.Commands);
        Assert.Single(view.Children);
    }


    [Fact(DisplayName = "流程详情按流程模板的种类分派事实段")]
    public void FlowDetailUsesTheTemplateKind()
    {
        FlowTemplateView dialogue = new(
            "对话",
            "内置对话",
            [],
            [new FlowStepView("回话", "回话", "Llm", FlowItemState.Pending, [], [], [], int.MaxValue, TaskSnapshots.Executor)],
            [],
            new FlowImplementation("dialogue"))
        {
            Kind = "code",
            Attributes =
            [
                new FlowAttributeView("model", "示例模型"),
                new FlowAttributeView("language", "zh-CN"),
                new FlowAttributeView("mode", "read"),
                new FlowAttributeView("tools", "file/read\nKuroeInfo，source"),
                new FlowAttributeView("rounds", "2"),
            ],
        };

        PageDocument view = Content(flows: new StubFlowTemplates(dialogue))
            .Read(FlowsPath().Append(PageKeys.Flow("对话", "dialogue")));

        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("回复语言：zh-CN", StringComparison.Ordinal));
        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("模式：只读", StringComparison.Ordinal));
        Assert.Contains(PageViews.Texts(view), line => line.Text.Contains("工具：file/read、KuroeInfo、source", StringComparison.Ordinal));
        Assert.DoesNotContain(PageViews.Texts(view), line => line.Text.StartsWith("节点属性", StringComparison.Ordinal));
    }

    /// <summary>流程列表的层级路径。</summary>
    private static PagePath FlowsPath() => PagePath.Empty.Append(PageNames.Root).Append(PageNames.Flows);

    /// <summary>工具页的层级路径。</summary>
    private static PagePath ToolsPath() => PagePath.Empty.Append(PageNames.Root).Append(PageNames.Tools);

    /// <summary>按用例构造一个流程模板。</summary>
    /// <param name="name">流程名。</param>
    /// <param name="implementation">流程实现标识。</param>
    private static FlowTemplateView Template(string name, string implementation) =>
        new(
            name,
            "示例流程",
            [new FlowStartPortView("目标", "Text", null, null, null, FlowStartKind.Content, null)],
            [
                new FlowStepView(
                    "节点甲",
                    "节点甲",
                    "Llm",
                    FlowItemState.Pending,
                    [],
                    [],
                    [],
                    100,
                    TaskSnapshots.Executor),
            ],
            [],
            new FlowImplementation(implementation))
        {
            Engine = "图流程",
        };

    /// <summary>装配一个内容来源，流程与工具端口由用例给出，其余端口给空替身。</summary>
    private static PageSource Content(
        StubFlowTemplates? flows = null,
        StubToolCatalog? tools = null,
        StubFlowLibrary? library = null) =>
        new(TestSession.Of(flows: flows, tools: tools, library: library));
}
