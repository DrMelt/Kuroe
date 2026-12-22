using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>图流程的视图：运行视图与模板视图带实现标识与步骤执行器身份，执行端口来自执行产出，
/// 节点属性与来源绑定从步骤事实读出。</summary>
public sealed class FlowViewPresentationTests
{
    [Fact(DisplayName = "运行视图带实现标识")]
    public void RuntimeViewCarriesImplementation()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));

        Assert.Equal("graph", done.View.Implementation.Value);
        Assert.NotEmpty(done.View.Steps);
    }

    [Fact(DisplayName = "模板视图带实现标识")]
    public void TemplateViewCarriesImplementation()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        FlowTemplateView template = environment.Templates.Find(new FlowName("默认"), new FlowImplementation("graph")).Value;

        Assert.Equal("graph", template.Implementation.Value);
        Assert.NotEmpty(template.Steps);
    }

    [Fact(DisplayName = "运行视图与模板视图的步骤执行器身份一致")]
    public void RuntimeAndTemplateViewsShareTheStepExecutor()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        FlowTemplateView template = environment.Templates
            .Find(new FlowName("默认"), new FlowImplementation("graph")).Value;

        string[] runtime = [.. done.View.Steps.Select(step => $"{step.Path}={step.Executor.Value}")];
        string[] projected = [.. template.Steps.Select(step => $"{step.Path}={step.Executor.Value}")];

        Assert.Equal(projected, runtime);
        Assert.All(runtime, entry => Assert.False(entry.EndsWith('='), $"{entry} 的执行器身份为空。"));
    }

    [Fact(DisplayName = "运行视图的步骤执行器身份来自节点类型绑定")]
    public void RuntimeStepExecutorComesFromTheNodeTypeBinding()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        FlowStepView plan = done.View.Steps[0];

        Assert.Equal(LlmExecutor, plan.Executor.Value);
    }

    [Fact(DisplayName = "执行视图的输出端口来自执行产出")]
    public void ExecutionOutputsComeFromTheExecutionOutput()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));

        Assert.Contains(
            done.View.Steps.SelectMany(step => step.Executions),
            execution => execution.Outputs.Count > 0);
    }

    [Fact(DisplayName = "运行视图的节点属性与来源绑定取自节点声明")]
    public void RuntimeViewCarriesTheNodeAttributesAndSourceBindings()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.SystemPromptFlow);

        TaskSnapshot done = environment.Settle(environment.Submit("目标"));

        Assert.Contains(
            done.View.Steps.SelectMany(step => step.Attributes),
            attribute => attribute.Name == "系统指令" && attribute.Value == "2 块");
        Assert.Contains(
            done.View.Steps.SelectMany(step => step.SourceBindings).Select(binding => binding.Text),
            text => text.Contains("目标←@目标", StringComparison.Ordinal));
    }

    private const string LlmExecutor = "host.ability.runner.llm";
}
