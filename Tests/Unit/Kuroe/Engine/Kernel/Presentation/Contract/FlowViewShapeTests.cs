using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Kernel.Presentation.Contract.Tests;

/// <summary>流程视图的必填项：实现标识在构造处给出，流程级属性缺省为空集合。</summary>
public sealed class FlowViewShapeTests
{
    private static readonly FlowImplementation Implementation = new("graph");

    [Fact(DisplayName = "流程视图带实现标识与属性")]
    public void FlowViewCarriesImplementationAndAttributes()
    {
        FlowView view = new(
            "demo",
            "graph",
            null,
            [],
            [],
            [],
            Implementation)
        {
            Attributes = [new FlowAttributeView("model", "示例模型")],
        };

        Assert.Equal(Implementation, view.Implementation);
        Assert.Single(view.Attributes);
    }

    [Fact(DisplayName = "属性为空集合时仍是有效视图")]
    public void EmptyAttributesAreAValidView()
    {
        FlowView view = new("demo", "graph", null, [], [], [], Implementation);

        Assert.Empty(view.Attributes);
    }

    [Fact(DisplayName = "步骤带执行器身份")]
    public void StepCarriesTheExecutorIdentity()
    {
        ExecutorIdentity executor = new("graph.test.executor");
        FlowStepView step = new("路径", "标签", "Llm", FlowItemState.Pending, [], [], [], 1, executor);

        Assert.Equal(executor, step.Executor);
    }

    [Fact(DisplayName = "流程模板带实现标识与属性")]
    public void TemplateCarriesImplementationAndAttributes()
    {
        FlowTemplateView template = new(
            "demo",
            null,
            [],
            [],
            [],
            new FlowImplementation("demo"))
        {
            Attributes = [new FlowAttributeView("checkpoint", "a")],
        };

        Assert.Equal("demo", template.Implementation.Value);
        Assert.Single(template.Attributes);
    }
}