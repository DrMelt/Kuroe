using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Maf.Control;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Host.FlowIntegration.Maf.Tests;

/// <summary>MAF 流程模板：模板带稳定实现标识与显示名，供同名多实现选择。</summary>
public sealed class MafFlowTemplatesTests
{
    [Fact(DisplayName = "MAF 模板带实现标识")]
    public void MafTemplateCarriesTheImplementation()
    {
        MafFlowDefinition definition = new(new FlowName("简单"), [], [], []);
        MafFlowTemplates templates = new(new MafFlowCatalog([definition]));

        FlowTemplateView view = Assert.Single(templates.All());

        Assert.Equal("maf", view.Implementation.Value);
        Assert.Equal("MAF 流程", view.Engine);
        Assert.Equal(FlowPageShapes.Block, view.Page);
        Assert.NotEmpty(view.Sections);
    }

    [Fact(DisplayName = "MAF 模板的步骤带执行装配给出的执行器身份")]
    public void MafTemplateStepCarriesTheInvocationExecutor()
    {
        ExecutorIdentity executor = new("maf.test.executor");
        MafStep step = new(
            new MafNodeId("唯一"),
            "唯一",
            [],
            new FixedInvocationFactory(executor),
            MafUpstreamInputs.Instance);
        MafFlowDefinition definition = new(new FlowName("标识"), [], [step], []);
        MafFlowTemplates templates = new(new MafFlowCatalog([definition]));

        FlowStepView view = Assert.Single(Assert.Single(templates.All()).Steps);

        Assert.Equal(executor, view.Executor);
    }

    [Fact(DisplayName = "MAF 表现段覆盖分组、步骤与发布次数")]
    public void MafSectionsCoverGroupingStepsAndPublications()
    {
        MafStep step = new(
            new MafNodeId("整体·成员"),
            "成员",
            [],
            new DummyInvocationFactory(),
            MafUpstreamInputs.Instance)
        {
            Path = MafPath.Of("整体", "成员"),
            Kind = "Llm",
        };
        MafContainer container = new(
            new MafNodeId("整体"),
            "整体",
            [step.Id],
            [],
            [])
        {
            Path = MafPath.Of("整体"),
        };
        MafFlowDefinition definition = new(new FlowName("分组"), [], [step], [])
        {
            Containers = [container],
        };
        MafFlowTemplates templates = new(new MafFlowCatalog([definition]));

        string[] titles = [.. Assert.Single(templates.All()).Sections.Select(section => section.Title)];

        Assert.Contains("分组", titles);
        Assert.Contains("步骤", titles);
        Assert.Contains("发布次数", titles);
        Assert.Contains("检查点", titles);
    }

    private sealed class FixedInvocationFactory(ExecutorIdentity executor) : IMafStepInvocationFactory
    {
        public ExecutorIdentity Executor => executor;

        public ErrorOr<ExecutionInvocation> Create(
            MafNodeId nodeId,
            string model,
            ExecutionParameterContext context) =>
            [Error.Failure("Test.Invocation", "测试不建立执行装配。")];
    }

    [Fact(DisplayName = "MAF 模板按容器分组呈现步骤")]
    public void MafTemplatePresentsContainerGroups()
    {
        MafStep step = new(
            new MafNodeId("整体·成员"),
            "成员",
            [],
            new DummyInvocationFactory(),
            MafUpstreamInputs.Instance)
        {
            Path = MafPath.Of("整体", "成员"),
            Kind = "Llm",
            InputPorts =
            [
                new MafInputPort(
                    new PortName("输入"),
                    ExecutionPortKind.Text,
                    Required: true,
                    Static: false,
                    Trigger: false,
                    DefaultText: null,
                    Source: "上游@输出",
                    Description: "输入说明"),
            ],
            OutputPlan =
            [
                new MafOutputPort(new PortName("输出"), ExecutionPortKind.Text)
                {
                    Constant = true,
                    Value = "固定值",
                    Description = "输出说明",
                    TypeName = "Text",
                },
            ],
        };
        MafContainer container = new(
            new MafNodeId("整体"),
            "整体",
            [step.Id],
            [],
            [])
        {
            Path = MafPath.Of("整体"),
        };
        MafFlowDefinition definition = new(new FlowName("分组"), [], [step], [])
        {
            Containers = [container],
        };
        MafFlowTemplates templates = new(new MafFlowCatalog([definition]));

        FlowTemplateView view = Assert.Single(templates.All());
        FlowStepView stepView = Assert.Single(view.Steps);

        Assert.Equal("整体", stepView.GroupPath);
        Assert.Equal("整体/成员", stepView.Path);
        Assert.Equal("Llm", stepView.Kind);
        Assert.Equal("上游@输出", Assert.Single(stepView.Inputs).Text);
        FlowPortView output = Assert.Single(stepView.Outputs);
        Assert.True(output.Constant);
        Assert.Equal("输出说明", output.Text);
        FlowGroupView group = Assert.Single(view.Groups);
        Assert.Equal("整体", group.Path);
        Assert.Equal([step.Path.Value], group.Members);
    }

    private sealed class DummyInvocationFactory : IMafStepInvocationFactory
    {
        public ExecutorIdentity Executor => new("maf.test.dummy");

        public ErrorOr<ExecutionInvocation> Create(
            MafNodeId nodeId,
            string model,
            ExecutionParameterContext context) =>
            [Error.Failure("Test.Invocation", "测试不建立执行装配。")];
    }
}