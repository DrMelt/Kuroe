using System.Text.Json;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Nodes;

/// <summary>输出端口：命名段交回与按端口消费，系统指令进入请求最前的系统指令通道。</summary>
public sealed class PortNodeTests
{
    [Fact(DisplayName = "端口输出向下游提供命名段")]
    public void Port_output_feeds_named_segment_to_downstream()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        ExecutionSnapshot implement = Assert.Single(environment.GraphExecutions(done, "实施"));
        Assert.Contains(implement.Input.Inputs, value =>
            value.Origin is ExecutionSource { Port: var port }
                && port.Value == "结论"
                && value.Text.Contains("结论产出"));
        Assert.DoesNotContain(implement.Input.Inputs, value => value.Text.Contains("理由产出"));
    }

    [Fact(DisplayName = "端口输出没有提交值时阻塞")]
    public void Port_output_without_submitted_values_blocks()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.SubmitsPorts = false;

        TaskId id = environment.Submit("目标");
        TaskSnapshot blocked = environment.Wait(id, snapshot => snapshot.State == TaskState.Blocked);

        Assert.Contains(blocked.View.Steps, step => step.State == FlowItemState.Blocked);
    }

    [Fact(DisplayName = "整节点引用作为命名端口载入")]
    public void Whole_node_reference_loads_as_named_port()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        // 复盘按端口引用取值，出处带端口名
        ExecutionSnapshot review = environment.Runner.Started
            .Single(execution => execution.Input.Node.Label.Value == "复盘")
            .Snapshot();
        Assert.Contains(review.Input.Inputs, value =>
            value.Origin is ExecutionSource { Port: var port } && port.Value == "理由");
    }

    [Fact(DisplayName = "上下文端口注入上游上下文并保留来源")]
    public void Context_port_injects_upstream_context_keeping_sources()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.ContextPortFlow);

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        ExecutionSnapshot report = Assert.Single(environment.GraphExecutions(done, "汇报"));

        // 上游执行的输入取值按原出处透传进下游
        Assert.Contains(report.Input.Inputs, value =>
            value.Origin is ExecutionSource source
                && source.Node == NodePath.Of("整体", "制定")
                && value.Text.Contains("计划产出"));
    }

    [Fact(DisplayName = "上下文输入把来源输出放在首位")]
    public void Context_input_places_source_output_first()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.ContextInputFlow);

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        ExecutionSnapshot implement = Assert.Single(environment.GraphExecutions(done, "实施"));

        // 上下文输入边与普通 From 各注入一次来源产出，两条取值来源相同
        InputValue[] values =
        [
            .. implement.Input.Inputs.Where(value => value.Port.Value != "MODEL_NAME"),
        ];
        Assert.Equal(2, values.Length);
        Assert.All(values, value => Assert.Equal("结论产出", value.Text));
    }

    [Fact(DisplayName = "只写 Context 条目、无数据 From 的节点也能启动：来源放行后启动，取值按原出处注入")]
    public void Context_only_node_starts_after_source_releases()
    {
        const string flow = """
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }, { "Name": "MODEL_NAME", "Type": "Text" }], "From": [ { "目标": "@目标" } ], "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Nodes": [
                { "Name": "准备", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Outputs": [{ "Name": "结论", "Type": "Text" }], "From": [ { "目标": "@目标" } ] },
                { "Name": "实施", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "Inputs": [{ "Name": "结论", "Type": "Context" }], "From": [ { "结论": "准备@结论" } ] }
              ] } } ]
            }
            """;

        using TestEnvironment environment = TestEnvironment.Create(flow);

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        ExecutionSnapshot implement = Assert.Single(environment.GraphExecutions(done, "实施"));
        Assert.Contains(implement.Input.Inputs, value => value.Text.Contains("结论产出"));
    }

    [Fact(DisplayName = "系统提示来自声明的块")]
    public void System_prompt_comes_from_the_declared_blocks()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.SystemPromptFlow);

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        ExecutionSnapshot execution = Assert.Single(environment.GraphExecutions(done, 0));

        // 系统指令来自节点声明的恒定块，组合发生在建立执行参数时
        LlmParameters declared = Assert.IsType<LlmNodeType>(execution.Input.Type).Parameters
            ?? throw new InvalidOperationException("Llm 节点缺少参数声明。");
        Assert.Equal(["固定背景一", "固定背景二"], declared.SystemPrompt);
    }

    [Fact(DisplayName = "契约工具模式列出声明的端口")]
    public void Contract_tool_schema_lists_declared_ports()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        IGraphExecution ported = environment.Runner.Started.Single(execution => execution.Input.OutputPorts.Count > 0);
        ToolFunction declared = Assert.Single(environment.PortToolFor(ported.Id).Functions);
        JsonElement properties = SchemaOf(Assert.Single(declared.Definition.Parameters)).GetProperty("properties");
        Assert.True(properties.TryGetProperty("结论", out _));
        Assert.True(properties.TryGetProperty("理由", out _));
    }

    [Fact(DisplayName = "已提交端口值可以再次提交覆盖")]
    public void Submitted_port_values_can_be_overwritten()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.DoubleSubmitPorts = true;
        environment.Runner.SecondPortValuesJson = """{ "结论": "覆盖结论" }""";

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.DoesNotContain(environment.Runner.Submissions, text => text.Contains("无需重复提交", StringComparison.Ordinal));
        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("本轮产出已齐备。", StringComparison.Ordinal));

        ExecutionSnapshot implement = Assert.Single(environment.GraphExecutions(done, "实施"));
        Assert.Contains(implement.Input.Inputs, value => value.Text.Contains("覆盖结论"));
    }

    [Fact(DisplayName = "端口可以分次提交，未提交的端口保留缺口")]
    public void Port_values_can_be_submitted_in_parts()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.DoubleSubmitPorts = true;
        environment.Runner.PortValuesJson = """{ "结论": "结论产出" }""";
        environment.Runner.SecondPortValuesJson = """{ "理由": "理由产出" }""";

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("本轮仍需交回：端口「理由」", StringComparison.Ordinal));
        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("本轮产出已齐备。", StringComparison.Ordinal));

        ExecutionSnapshot implement = Assert.Single(environment.GraphExecutions(done, "实施"));
        Assert.Contains(implement.Input.Inputs, value => value.Text.Contains("结论产出"));
        ExecutionSnapshot review = Assert.Single(environment.GraphExecutions(done, "复盘"));
        Assert.Contains(review.Input.Inputs, value => value.Text.Contains("理由产出"));
    }

    [Fact(DisplayName = "端口键含 at 符号的提交被拒绝")]
    public void Port_submission_with_at_in_key_is_rejected()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.PortValuesJson = """{ "结论@成员": "结论产出", "理由": "理由产出" }""";

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        Assert.Contains(environment.Runner.Submissions, text => text.Contains("端口名不能为空或含 @"));
    }

    [Fact(DisplayName = "Signal 端口交回端口名即收口，空值不算缺，本轮产出按声明齐备")]
    public void Signal_port_settles_the_round_on_its_name_alone()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.SignalPortFlow);

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Contains(environment.Runner.Submissions,
            text => text.Contains("本轮产出已齐备。", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Signal 端口的取值不承载内容，下游取不到它")]
    public void Signal_port_content_stays_out_of_downstream_inputs()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.SignalPortFlow);
        environment.Runner.PortValuesJsonFor = execution =>
            execution.Input.Node.Label.Value == "动手" ? """{ "完成": "本轮标记" }""" : null;

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Settle(id);

        Assert.Equal(TaskState.Done, done.State);

        ExecutionSnapshot finish = Assert.Single(environment.GraphExecutions(done, "收尾"));
        Assert.DoesNotContain(finish.Input.Inputs, value => value.Port.Value != "MODEL_NAME");
    }

    [Fact(DisplayName = "Signal 端口未交回时本轮不收口，节点停在阻塞")]
    public void Signal_port_without_its_submission_blocks()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.SignalPortFlow);
        environment.Runner.SubmitsPorts = false;

        TaskId id = environment.Submit("目标");
        TaskSnapshot blocked = environment.Wait(id, snapshot => snapshot.State == TaskState.Blocked);

        Assert.Contains(blocked.View.Steps, step => step.State == FlowItemState.Blocked);
    }

    [Fact(DisplayName = "端口交回工具的参数 schema 按需交回端口列出 Signal 端口")]
    public void Contract_tool_schema_lists_the_signal_port()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.SignalPortFlow);

        TaskId id = environment.Submit("目标");
        environment.Settle(id);

        IGraphExecution moved = environment.Runner.Started.Single(execution => execution.Input.Node.Label.Value == "动手");
        ToolFunction declared = Assert.Single(environment.PortToolFor(moved.Id).Functions);

        JsonElement properties = SchemaOf(Assert.Single(declared.Definition.Parameters)).GetProperty("properties");
        Assert.True(properties.TryGetProperty("完成", out _));
    }
    /// <summary>写出参数 schema 的属性对象。</summary>
    private static JsonElement SchemaOf(ToolParameter parameter)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            parameter.WriteSchema(writer);
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return document.RootElement.Clone();
    }
}
