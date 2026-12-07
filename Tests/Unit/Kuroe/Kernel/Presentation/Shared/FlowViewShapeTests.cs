using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Kernel.Presentation.Shared.Tests;

/// <summary>流程视图的必填项：实现标识、页面形态与表现段在构造处给出，表现段可以为空集合但不留空值。</summary>
public sealed class FlowViewShapeTests
{
    private static readonly FlowImplementation Implementation = new("graph");

    [Fact(DisplayName = "流程视图带实现标识、页面形态与表现段")]
    public void Flow_view_carries_implementation_page_and_sections()
    {
        FlowView view = new(
            "demo",
            "graph",
            null,
            [],
            [],
            [],
            Implementation,
            FlowPageShapes.Block,
            [new FlowPresentationSection("段", [new FlowSectionElement.Field("名称", "取值")])]);

        Assert.Equal(Implementation, view.Implementation);
        Assert.Equal(FlowPageShapes.Block, view.Page);
        Assert.Single(view.Sections);
    }

    [Fact(DisplayName = "表现段为空集合时仍是有效视图")]
    public void Empty_sections_are_a_valid_view()
    {
        FlowView view = new("demo", "graph", null, [], [], [], Implementation, FlowPageShapes.Chat, []);

        Assert.Empty(view.Sections);
        Assert.Equal(FlowPageShapes.Chat, view.Page);
    }

    [Fact(DisplayName = "步骤带执行器身份")]
    public void Step_carries_the_executor_identity()
    {
        ExecutorIdentity executor = new("graph.test.executor");
        FlowStepView step = new("路径", "标签", "Llm", FlowItemState.Pending, [], [], [], 1, executor);

        Assert.Equal(executor, step.Executor);
    }

    [Fact(DisplayName = "页面形态常量是块页面与对话页面")]
    public void Page_shape_constants_are_block_and_chat()
    {
        Assert.Equal("block", FlowPageShapes.Block.Value);
        Assert.Equal("chat", FlowPageShapes.Chat.Value);
        Assert.NotEqual(FlowPageShapes.Block, FlowPageShapes.Chat);
    }

    [Fact(DisplayName = "流程模板的页面形态与表现段必填")]
    public void Template_carries_page_and_sections()
    {
        FlowTemplateView template = new(
            "demo",
            null,
            [],
            [],
            [],
            new FlowImplementation("demo"),
            FlowPageShapes.Block,
            [new FlowPresentationSection("段", [])]);

        Assert.Equal("demo", template.Implementation.Value);
        Assert.Equal(FlowPageShapes.Block, template.Page);
        Assert.Single(template.Sections);
    }
}