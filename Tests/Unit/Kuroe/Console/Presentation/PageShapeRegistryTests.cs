using ErrorOr;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Presentation.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>页面形态注册表：同一形态重复登记被拒绝且先登记者不被覆盖，启动期缺形态一次列出全部缺失形态，
/// 未登记形态取构造返回错误而不退化到块页面。</summary>
public sealed class PageShapeRegistryTests
{
    private static readonly FlowPageShape Extra = new("extra");

    [Fact(DisplayName = "重复登记同一形态被拒绝且先登记者不被覆盖")]
    public void Duplicate_registration_is_rejected_and_the_first_stays()
    {
        PageShapeRegistry registry = PageShapeRegistry.WithBuiltInShapes().Value;
        FlowPageShape shape = new("sample");

        Assert.False(registry.Register(new LabelledShape(shape, "第一")).IsError);
        ErrorOr<Success> duplicate = registry.Register(new LabelledShape(shape, "第二"));

        Assert.True(duplicate.IsError);
        Assert.Equal(TuiErrorCodes.PageShape, duplicate.FirstError.Code);
        Assert.Equal("第一", OnlyLine(registry.Of(shape, []).Value));
    }

    [Fact(DisplayName = "内置形态不被后登记者覆盖")]
    public void A_builtin_shape_is_not_overwritten()
    {
        PageShapeRegistry registry = PageShapeRegistry.WithBuiltInShapes().Value;
        PageSegment[] segments = [new PageSegment.Text([PageLine.Plain("正文")])];

        ErrorOr<Success> duplicate = registry.Register(new LabelledShape(FlowPageShapes.Block, "第二"));

        Assert.True(duplicate.IsError);
        PageViewModel.BlockPage block = Assert.IsType<PageViewModel.BlockPage>(
            registry.Of(FlowPageShapes.Block, segments).Value);
        Assert.Same(segments[0], Assert.Single(block.Segments));
    }

    [Fact(DisplayName = "启动期一次列出全部缺失形态")]
    public void Startup_lists_every_missing_shape()
    {
        PageShapeRegistry registry = new();

        ErrorOr<Success> missing = registry.Verify([FlowPageShapes.Block, FlowPageShapes.Chat, Extra]);

        Assert.True(missing.IsError);
        Assert.Equal(TuiErrorCodes.PageShape, missing.FirstError.Code);
        Error error = Assert.Single(missing.ErrorsOrEmptyList);
        Assert.Contains(FlowPageShapes.Block.Value, error.Description, StringComparison.Ordinal);
        Assert.Contains(FlowPageShapes.Chat.Value, error.Description, StringComparison.Ordinal);
        Assert.Contains(Extra.Value, error.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "内置形态齐备时启动期校验通过")]
    public void Startup_passes_when_every_shape_is_registered()
    {
        PageShapeRegistry registry = PageShapeRegistry.WithBuiltInShapes().Value;

        Assert.False(registry.Verify([FlowPageShapes.Block, FlowPageShapes.Chat]).IsError);
    }

    [Fact(DisplayName = "对话形态缺少工作区时返回错误而不退化为块页面")]
    public void A_chat_shape_without_a_workspace_reports_an_error()
    {
        PageShapeRegistry registry = PageShapeRegistry.WithBuiltInShapes().Value;

        ErrorOr<PageViewModel> view = registry.Of(
            FlowPageShapes.Chat,
            [new PageSegment.Text([PageLine.Plain("正文")])]);

        Assert.True(view.IsError);
        Assert.Equal(TuiErrorCodes.PageShape, view.FirstError.Code);
    }

    [Fact(DisplayName = "未登记形态取构造返回错误而不退化到块页面")]
    public void An_unregistered_shape_reports_an_error()
    {
        PageShapeRegistry registry = PageShapeRegistry.WithBuiltInShapes().Value;

        ErrorOr<PageViewModel> view = registry.Of(Extra, [new PageSegment.Text([PageLine.Plain("正文")])]);

        Assert.True(view.IsError);
        Assert.Equal(TuiErrorCodes.PageShape, view.FirstError.Code);
    }

    /// <summary>块页面里唯一一行文本。</summary>
    /// <param name="view">页面 ViewModel。</param>
    private static string OnlyLine(PageViewModel view) =>
        Assert.Single(Assert.IsType<PageSegment.Text>(
            Assert.Single(Assert.IsType<PageViewModel.BlockPage>(view).Segments)).Lines).Text;

    /// <summary>按给定形态给出的页面构造，页面里只有一行给定标签。</summary>
    /// <param name="shape">承担的页面形态。</param>
    /// <param name="label">页面里的唯一一行文本。</param>
    private sealed class LabelledShape(FlowPageShape shape, string label) : IPageShapeConstructor
    {
        /// <inheritdoc/>
        public FlowPageShape Shape => shape;

        /// <inheritdoc/>
        public ErrorOr<PageViewModel> Construct(IReadOnlyList<PageSegment> segments, PageChat? chat) =>
            new PageViewModel.BlockPage([new PageSegment.Text([PageLine.Plain(label)])]);
    }
}