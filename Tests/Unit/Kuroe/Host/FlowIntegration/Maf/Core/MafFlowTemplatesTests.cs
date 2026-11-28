using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Control;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Host.FlowIntegration.Maf.Tests;

/// <summary>MAF 流程模板：模板带稳定实现标识与显示名，供同名多实现选择。</summary>
public sealed class MafFlowTemplatesTests
{
    [Fact(DisplayName = "MAF 模板带实现标识")]
    public void Maf_template_carries_the_implementation()
    {
        MafFlowDefinition definition = new(new FlowName("简单"), [], [], []);
        MafFlowTemplates templates = new(new MafFlowCatalog([definition]));

        FlowTemplateView view = Assert.Single(templates.All());

        Assert.Equal("maf", view.Implementation?.Value);
        Assert.Equal("MAF 流程", view.Engine);
    }

    [Fact(DisplayName = "MAF 模板按容器分组呈现步骤")]
    public void Maf_template_presents_container_groups()
    {
        MafStep step = new(
            new MafNodeId("整体·甲"),
            "甲",
            [],
            new DummyInvocationFactory(),
            MafUpstreamInputs.Instance)
        {
            Path = MafPath.Of("整体", "甲"),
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

        Assert.Equal("整体", Assert.Single(view.Steps).GroupPath);
        FlowGroupView group = Assert.Single(view.Groups);
        Assert.Equal("整体", group.Path);
        Assert.Equal([step.Id.Value], group.Members);
    }

    private sealed class DummyInvocationFactory : IMafStepInvocationFactory
    {
        public ErrorOr<ExecutionInvocation> Create(
            MafNodeId step,
            string model,
            ExecutionParameterContext context) =>
            [Error.Failure("Test.Invocation", "测试不建立执行装配。")];
    }
}