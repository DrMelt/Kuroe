using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>图流程的视图：运行视图与模板视图带实现标识、块页面形态、表现段与步骤执行器身份，执行端口来自执行产出。</summary>
public sealed class FlowViewPresentationTests
{
    [Fact(DisplayName = "运行视图带实现标识与块页面形态")]
    public void Runtime_view_carries_implementation_and_block_page()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));

        Assert.Equal("graph", done.View.Implementation.Value);
        Assert.Equal(FlowPageShapes.Block, done.View.Page);
        Assert.NotEmpty(done.View.Sections);
    }

    [Fact(DisplayName = "模板视图带实现标识与块页面形态")]
    public void Template_view_carries_implementation_and_block_page()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        FlowTemplateView template = environment.Templates.Find(new FlowName("默认"), new FlowImplementation("graph")).Value;

        Assert.Equal("graph", template.Implementation.Value);
        Assert.Equal(FlowPageShapes.Block, template.Page);
        Assert.NotEmpty(template.Sections);
    }

    [Fact(DisplayName = "运行视图与模板视图的步骤执行器身份一致")]
    public void Runtime_and_template_views_share_the_step_executor()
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
    public void Runtime_step_executor_comes_from_the_node_type_binding()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));
        FlowStepView plan = done.View.Steps[0];

        Assert.Equal(LlmExecutor, plan.Executor.Value);
    }

    [Fact(DisplayName = "执行视图的输出端口来自执行产出")]
    public void Execution_outputs_come_from_the_execution_output()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));

        Assert.Contains(
            done.View.Steps.SelectMany(step => step.Executions),
            execution => execution.Outputs.Count > 0);
    }

    [Fact(DisplayName = "运行视图的节点属性与来源绑定取自节点声明")]
    public void Runtime_sections_carry_the_node_attributes_and_source_bindings()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.SystemPromptFlow);

        TaskSnapshot done = environment.Settle(environment.Submit("目标"));

        FlowPresentationSection attributes = done.View.Sections.Single(section => section.Title == "节点属性");
        Assert.Contains(
            attributes.Elements.OfType<FlowSectionElement.Text>().SelectMany(text => text.Lines),
            line => line.Contains("系统指令：2 块", StringComparison.Ordinal));

        FlowPresentationSection bindings = done.View.Sections.Single(section => section.Title == "端口绑定");
        Assert.Contains(
            bindings.Elements.OfType<FlowSectionElement.Text>().SelectMany(text => text.Lines),
            line => line.Contains("目标←@目标", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "表现段覆盖节点属性、容器发布、实例、端口绑定与恢复标记")]
    public void Sections_cover_attributes_publications_instances_bindings_and_restore_marks()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        TaskSnapshot done = environment.Settle(environment.Submit("补齐 README"));

        string[] titles = [.. done.View.Sections.Select(section => section.Title)];

        Assert.Contains("节点属性", titles);
        Assert.Contains("端口绑定", titles);
        Assert.Contains("实例", titles);
        Assert.Contains("容器发布", titles);
        Assert.Contains("恢复标记", titles);
    }

    private const string LlmExecutor = "host.ability.runner.llm";
}