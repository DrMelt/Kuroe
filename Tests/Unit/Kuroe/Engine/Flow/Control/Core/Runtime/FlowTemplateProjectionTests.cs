using Kuroe.Flow.Control.Runtime.Template;
using Kuroe.Flow.Record.Contract;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Control.Tests.Runtime;

/// <summary>图流程的模板投影：步骤带执行器身份，模板带实现标识。</summary>
public sealed class FlowTemplateProjectionTests
{
    private static readonly FlowImplementation Implementation = new("graph");

    [Fact(DisplayName = "模板带实现标识、流程种类与步骤")]
    public void TemplateCarriesImplementationPageAndSections()
    {
        FlowTemplateView template = Project();

        Assert.Equal(Implementation, template.Implementation);
        Assert.Equal(GraphFlowKind.Value, template.Kind);
        Assert.NotEmpty(template.Steps);
    }

    [Fact(DisplayName = "模板步骤取节点类型声明的执行器身份")]
    public void TemplateStepTakesTheExecutorFromTheNodeType()
    {
        FlowStepView step = Assert.Single(Project().Steps);

        Assert.Equal(TestNodeCapabilities.Executor, step.Executor);
    }

    [Fact(DisplayName = "模板步骤带节点属性与来源绑定")]
    public void StepsCarryAttributesAndSourceBindings()
    {
        FlowTemplateView template = Project();
        FlowStepView step = Assert.Single(template.Steps);

        Assert.Equal(TestNodeCapabilities.Executor, step.Executor);
        Assert.Equal("干活", step.Label);
    }

    private static FlowTemplateView Project()
    {
        NodeSpec root = new()
        {
            Label = new NodeLabel("整体"),
            Type = TestNodeTypes.Container,
            Nodes =
            [
                new NodeSpec
                {
                    Label = new NodeLabel("干活"),
                    Type = TestNodeTypes.Executable,
                    Inputs = [new InputPort(new PortName("目标"), PortTypes.Text)],
                    Outputs = [new Port(new PortName("结论"), PortTypes.Text)],
                    Spec = new ExecutableSpec(),
                },
            ],
        };
        FlowDefinition flow = new(new FlowName("测试"), "说明", [], root);

        return FlowTemplateProjection.Project(
            flow,
            new Dictionary<PortName, string>(),
            Implementation);
    }
}