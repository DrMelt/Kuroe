using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools.Tests;

/// <summary>交回端口产出的载体：说明只写用途，结构 schema 给出端口与形状，回执给出本轮尚缺的端口。</summary>
public sealed class PortToolTests
{
    private static readonly ExecutionPortName Conclusion = new("结论");
    private static readonly ExecutionPortName Reason = new("理由");

    [Fact(DisplayName = "说明陈述目的且不重复端口")]
    public void Description_states_the_purpose_without_repeating_ports()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion), Port(Reason)]);

        ToolFunction function = Assert.Single(tool.Functions);
        Assert.Equal("提交或覆盖本执行节点命名输出端口的值。", function.Definition.Description);

        JsonElement properties = SchemaOf(Assert.Single(function.Definition.Parameters))
            .GetProperty("properties");
        Assert.True(properties.TryGetProperty("结论", out _));
        Assert.True(properties.TryGetProperty("理由", out _));
    }

    [Fact(DisplayName = "提交渲染已记录与剩余端口")]
    public void Submit_renders_the_recorded_ports_and_the_remaining_ones()
    {
        FakeEntry submitter = new()
        {
            Outcome = Status([Reason]),
        };
        PortTool tool = new(submitter, [Port(Conclusion), Port(Reason)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": "完成" }""")));

        Assert.False(result.IsError);
        JsonElement data = result.Value.Data;
        Assert.Equal(["结论"], data.GetProperty("recorded").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(["理由"], data.GetProperty("outstanding").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("本轮仍需交回：端口「理由」。", data.GetProperty("guidance").GetString());
    }

    [Fact(DisplayName = "提交成功回执带出规则状态")]
    public void Submit_renders_rule_states()
    {
        ExecutionPortName port = new("继续实施信号");
        ExecutionRule rule = new(
            new ExecutionRuleName("路由互斥"),
            new ExecutionExpression.Port(port),
            "必须触发");
        FakeEntry submitter = new()
        {
            DeclaredRules = Rules(rule),
            Outcome = StatusWithRule(
                rule,
                ExecutionRuleOutcome.Satisfied,
                new ExecutionRulePortEvaluation(port, ExecutionRulePortState.Fired)),
        };
        PortTool tool = new(submitter, [TriggerSignal(port)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "继续实施信号": { "trigger": true } }""")));

        Assert.False(result.IsError);
        JsonElement ruleStatus = Assert.Single(result.Value.Data.GetProperty("rules").EnumerateArray());
        Assert.Equal("Satisfied", ruleStatus.GetProperty("outcome").GetString());
        Assert.Equal("Fired", ruleStatus.GetProperty("actual").GetProperty("继续实施信号").GetString());
    }

    [Fact(DisplayName = "顶层键只认声明端口名，trigger 写在顶层按未知端口拒绝")]
    public void Submit_rejects_a_top_level_trigger_key_as_an_unknown_port()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": "完成", "trigger": false }""")));

        Assert.True(result.IsError);
        Assert.Contains("不认识端口 trigger", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("应提交 结论", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "端口名按原文匹配，大小写不同按未知端口拒绝")]
    public void Submit_rejects_a_case_different_port_name()
    {
        PortTool tool = new(new FakeEntry(),
            [Port(new ExecutionPortName("Trigger"))]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "trigger": "完成" }""")));

        Assert.True(result.IsError);
        Assert.Contains("不认识端口 trigger", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("应提交 Trigger", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "声明端口名恰为 trigger 时按普通端口接受")]
    public void Submit_accepts_a_port_named_trigger()
    {
        PortTool tool = new(new FakeEntry(),
            [Port(new ExecutionPortName("trigger"))]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "trigger": "完成" }""")));

        Assert.False(result.IsError);
    }

    [Fact(DisplayName = "对象字段按原文匹配，大小写不同按未知键拒绝")]
    public void Submit_rejects_a_case_different_object_field()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": { "Text": "完成", "trigger": true } }""")));

        Assert.True(result.IsError);
        Assert.Contains("不认识键 Text", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "端口名首尾空白按端口名规则去掉后匹配")]
    public void Submit_normalizes_surrounding_whitespace_in_port_names()
    {
        FakeEntry submitter = new();
        PortTool tool = new(submitter, [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ " 结论 ": "完成" }""")));

        Assert.False(result.IsError);
        IReadOnlyList<ExecutionOutputValue> submitted = submitter.Submitted
            ?? throw new InvalidOperationException("端口没有提交。");
        Assert.Contains(submitted, value => value.Port == Conclusion);
    }

    [Fact(DisplayName = "去掉首尾空白后同名的端口键按重复提交拒绝")]
    public void Submit_rejects_duplicate_port_names_after_normalization()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": "完成", " 结论 ": "重复" }""")));

        Assert.True(result.IsError);
        Assert.Contains("重复提交", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "普通端口不接受 JSON null")]
    public void Submit_rejects_a_null_plain_port_value()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": null }""")));

        Assert.True(result.IsError);
        Assert.Contains("普通端口只接受文本", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交接受严格触发对象")]
    public void Submit_accepts_strict_trigger_objects()
    {
        ExecutionPortName signal = new("信号");
        PortTool tool = new(new FakeEntry(),
        [
            TextTrigger(Conclusion),
            TriggerSignal(signal),
        ]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson",
                """{ "结论": { "text": "完成", "trigger": true }, "信号": { "trigger": false } }""")));

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Data.GetProperty("recorded").GetArrayLength());
        Assert.Equal(0, result.Value.Data.GetProperty("outstanding").GetArrayLength());
    }

    [Fact(DisplayName = "端口说明进入参数 schema")]
    public void Port_description_enters_the_parameter_schema()
    {
        ExecutionOutputPort port = new(Conclusion, ExecutionPortKind.Signal, true, true, "完成信号");
        PortTool tool = new(new FakeEntry(), [port]);

        JsonElement schema = SchemaOf(
            Assert.Single(Assert.Single(tool.Functions).Definition.Parameters));

        Assert.Equal(
            "完成信号",
            schema.GetProperty("properties").GetProperty("结论").GetProperty("description").GetString());
    }

    [Fact(DisplayName = "触发字段说明只描述字段含义")]
    public void Trigger_field_description_describes_the_value_only()
    {
        PortTool tool = new(new FakeEntry(), [TextTrigger(Conclusion)]);

        JsonElement trigger = SchemaOf(
                Assert.Single(Assert.Single(tool.Functions).Definition.Parameters))
            .GetProperty("properties").GetProperty("结论")
            .GetProperty("properties").GetProperty("trigger");

        Assert.Equal("本次产出的触发值", trigger.GetProperty("description").GetString());
    }

    [Fact(DisplayName = "提交拒绝把文本触发端口写成文本")]
    public void Submit_rejects_a_text_trigger_port_written_as_text()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": "完成" }""")));

        Assert.True(result.IsError);
        Assert.Contains("取值必须是对象", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝没有触发位的文本触发对象")]
    public void Submit_rejects_a_text_trigger_object_without_the_trigger_bit()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": { "text": "完成" } }""")));

        Assert.True(result.IsError);
        Assert.Contains("对象必须写 trigger", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝把信号触发端口写成布尔")]
    public void Submit_rejects_a_signal_trigger_port_written_as_a_boolean()
    {
        ExecutionPortName signal = new("信号");
        PortTool tool = new(new FakeEntry(),
            [TriggerSignal(signal)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "信号": false }""")));

        Assert.True(result.IsError);
        Assert.Contains("取值必须是对象", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝没有触发位的信号触发对象")]
    public void Submit_rejects_a_signal_trigger_object_without_the_trigger_bit()
    {
        ExecutionPortName signal = new("信号");
        PortTool tool = new(new FakeEntry(),
            [TriggerSignal(signal)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "信号": {} }""")));

        Assert.True(result.IsError);
        Assert.Contains("对象必须写 trigger", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "定义在参数模式声明端口结构")]
    public void Definition_declares_the_port_structure_in_the_parameter_schema()
    {
        ExecutionPortName signal = new("信号");
        ExecutionPortName completed = new("完成");
        PortTool tool = new(new FakeEntry(),
        [
            new ExecutionOutputPort(Conclusion, ExecutionPortKind.Text, true, true, "是否通过"),
            TriggerSignal(signal),
            Port(Reason),
            PlainSignal(completed),
        ]);

        ToolParameter parameter = Assert.Single(Assert.Single(tool.Functions).Definition.Parameters);
        Assert.IsNotType<IToolTextParameter>(parameter.Shape, exactMatch: false);
        Assert.IsNotType<IToolFlagParameter>(parameter.Shape, exactMatch: false);
        JsonElement schema = SchemaOf(parameter);
        Assert.Equal(
            "端口名到值的对象。可只提交需要新增或覆盖的端口，未提交的端口保留先前的值；不能提交未声明的端口，触发位写在端口对象内。",
            schema.GetProperty("description").GetString());
        JsonElement properties = schema.GetProperty("properties");
        JsonElement text = properties.GetProperty("结论");
        JsonElement pulse = properties.GetProperty("信号");
        JsonElement plain = properties.GetProperty("完成");
        Assert.Multiple(
            () => Assert.Equal("object", text.GetProperty("type").GetString()),
            () => Assert.Equal("是否通过", text.GetProperty("description").GetString()),
            () => Assert.Equal(["text", "trigger"], Required(text)),
            () => Assert.Equal("string", text.GetProperty("properties").GetProperty("text").GetProperty("type").GetString()),
            () => Assert.Equal("交回的文本", text.GetProperty("properties").GetProperty("text").GetProperty("description").GetString()),
            () => Assert.Equal("boolean", text.GetProperty("properties").GetProperty("trigger").GetProperty("type").GetString()),
            () => Assert.Equal("object", pulse.GetProperty("type").GetString()),
            () => Assert.Equal(["trigger"], Required(pulse)),
            () => Assert.False(pulse.GetProperty("properties").TryGetProperty("text", out _)),
            () => Assert.Equal("string", properties.GetProperty("理由").GetProperty("type").GetString()),
            () => Assert.Equal("string", plain.GetProperty("type").GetString()),
            () => Assert.Equal("交回空文本或端口名，内容不进入产出", plain.GetProperty("description").GetString()),
            () => Assert.False(schema.TryGetProperty("required", out _)),
            () => Assert.Equal(1, schema.GetProperty("minProperties").GetInt32()),
            () => Assert.False(schema.GetProperty("additionalProperties").GetBoolean()));
    }

    [Fact(DisplayName = "没有端口时定义省略参数模式")]
    public void Definition_omits_the_parameter_schema_without_ports()
    {
        PortTool withoutPorts = new(new FakeEntry(), null);
        PortTool withEmptyList = new(new FakeEntry(), []);

        Assert.IsType<IToolTextParameter>(
            Assert.Single(Assert.Single(withoutPorts.Functions).Definition.Parameters).Shape, exactMatch: false);
        Assert.IsType<IToolTextParameter>(
            Assert.Single(Assert.Single(withEmptyList.Functions).Definition.Parameters).Shape, exactMatch: false);
    }

    [Fact(DisplayName = "提交拒绝没有文本的文本触发对象")]
    public void Submit_rejects_a_text_trigger_object_without_text()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": { "trigger": true } }""")));

        Assert.True(result.IsError);
        Assert.Contains("对象必须写 text", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝非文本的文本值")]
    public void Submit_rejects_a_non_text_text_value()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": { "text": 1, "trigger": true } }""")));

        Assert.True(result.IsError);
        Assert.Contains("text 必须是文本", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝触发对象中的未知键")]
    public void Submit_rejects_an_unknown_key_in_a_trigger_object()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": { "text": "完成", "trigger": true, "其他": 1 } }""")));

        Assert.True(result.IsError);
        Assert.Contains("不认识键 其他", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝非布尔的触发位")]
    public void Submit_rejects_a_non_boolean_trigger_bit()
    {
        ExecutionPortName signal = new("信号");
        PortTool tool = new(new FakeEntry(),
            [TriggerSignal(signal)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "信号": { "trigger": "是" } }""")));

        Assert.True(result.IsError);
        Assert.Contains("trigger 必须是 true 或 false", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝普通文本端口上的对象")]
    public void Submit_rejects_an_object_on_a_plain_text_port()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": { "text": "完成" } }""")));

        Assert.True(result.IsError);
        Assert.Contains("普通端口只接受文本", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交从模型读取结构化实参")]
    public void Submit_reads_a_structured_argument_from_the_model()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        using JsonDocument document = JsonDocument.Parse("""{ "结论": { "text": "完成", "trigger": true } }""");
        ToolArguments arguments = new(new Dictionary<string, object?>
        {
            ["valuesJson"] = document.RootElement.Clone(),
        });

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions).Invoke(arguments);

        Assert.False(result.IsError);
        Assert.Single(result.Value.Data.GetProperty("recorded").EnumerateArray());
    }

    [Fact(DisplayName = "提交在恢复后读取字典实参")]
    public void Submit_reads_a_dictionary_argument_after_restore()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ToolArguments arguments = new(new Dictionary<string, object?>
        {
            ["valuesJson"] = new Dictionary<string, object?>
            {
                ["结论"] = new Dictionary<string, object?>
                {
                    ["text"] = "完成",
                    ["trigger"] = true,
                },
            },
        });

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions).Invoke(arguments);

        Assert.False(result.IsError);
        Assert.Single(result.Value.Data.GetProperty("recorded").EnumerateArray());
    }

    [Fact(DisplayName = "提交错误返回给模型")]
    public void Submit_error_is_returned_to_the_model()
    {
        FakeEntry submitter = new()
        {
            Failure = Error.Validation("Port.Rejected", "端口值不合法。"),
        };
        PortTool tool = new(submitter, [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = Assert.Single(tool.Functions)
            .Invoke(Given(("valuesJson", """{ "结论": "完成" }""")));

        Assert.True(result.IsError);
        Assert.Equal("端口值不合法。", result.FirstError.Description);
    }

    [Fact(DisplayName = "规则要求触发时该端口写出触发条件摘要")]
    public void Trigger_requirement_states_the_fired_demand()
    {
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(PortRule(Conclusion)) }, [TextTrigger(Conclusion)]);

        Assert.Equal("要求触发", Requirement(tool, "结论"));
    }

    [Fact(DisplayName = "要求不触发时摘要随之改写")]
    public void Trigger_requirement_states_the_unfired_demand()
    {
        ExecutionRule unfired = new(
            new ExecutionRuleName("不结论"),
            new ExecutionExpression.Not(new ExecutionExpression.Port(Conclusion)));
        ExecutionRule withState = new(
            new ExecutionRuleName("结论不触发"),
            new ExecutionExpression.Port(Conclusion, ExecutionTriggerState.Unfired));

        Assert.Equal("要求不触发", Requirement(new PortTool(new FakeEntry { DeclaredRules = Rules(unfired) }, [TextTrigger(Conclusion)]), "结论"));
        Assert.Equal("要求不触发", Requirement(new PortTool(new FakeEntry { DeclaredRules = Rules(withState) }, [TextTrigger(Conclusion)]), "结论"));
    }

    [Fact(DisplayName = "未声明规则时没有触发条件摘要")]
    public void Trigger_requirement_is_absent_without_rules()
    {
        PortTool withoutRules = new(new FakeEntry(), [TextTrigger(Conclusion)]);
        PortTool withEmptyRules = new(new FakeEntry { DeclaredRules = ExecutionRuleTable.Empty }, [TextTrigger(Conclusion)]);

        Assert.Null(Requirement(withoutRules, "结论"));
        Assert.Null(Requirement(withEmptyRules, "结论"));
    }

    [Fact(DisplayName = "摘要只陈述触发位要求，不写产出方式与交回要求")]
    public void Trigger_requirement_states_the_trigger_bit_only()
    {
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(PortRule(Conclusion)) }, [TextTrigger(Conclusion)]);

        string requirement = Requirement(tool, "结论")
            ?? throw new InvalidOperationException("没有写出触发条件摘要。");
        Assert.Equal("要求触发", requirement);
        Assert.DoesNotContain("提交", requirement, StringComparison.Ordinal);
        Assert.DoesNotContain("交回", requirement, StringComparison.Ordinal);
        Assert.DoesNotContain("覆盖", requirement, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "摘要不改动必填与其他 schema 字段")]
    public void Trigger_requirement_leaves_the_rest_of_the_schema_alone()
    {
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(PortRule(Conclusion)) }, [TextTrigger(Conclusion)]);

        JsonElement schema = SchemaOf(Assert.Single(Assert.Single(tool.Functions).Definition.Parameters));
        JsonElement port = schema.GetProperty("properties").GetProperty("结论");
        Assert.Multiple(
            () => Assert.Equal("要求触发", port.GetProperty("triggerRequirement").GetString()),
            () => Assert.Equal("object", port.GetProperty("type").GetString()),
            () => Assert.Equal(["text", "trigger"], Required(port)),
            () => Assert.Equal("boolean", port.GetProperty("properties").GetProperty("trigger").GetProperty("type").GetString()),
            () => Assert.Equal("本次产出的触发值",
                port.GetProperty("properties").GetProperty("trigger").GetProperty("description").GetString()),
            () => Assert.False(port.GetProperty("additionalProperties").GetBoolean()),
            () => Assert.False(schema.TryGetProperty("required", out _)),
            () => Assert.Equal(1, schema.GetProperty("minProperties").GetInt32()),
            () => Assert.Equal(
                "提交或覆盖本执行节点命名输出端口的值。",
                Assert.Single(tool.Functions).Definition.Description));
    }

    [Fact(DisplayName = "规则自动进入交回 schema 约束")]
    public void Schema_lists_rule_constraints()
    {
        ExecutionRule rule = new(
            new ExecutionRuleName("路由互斥"),
            new ExecutionExpression.Count(
                [new ExecutionExpression.Port(Conclusion), new ExecutionExpression.Port(Reason)],
                ExecutionComparison.Exactly,
                1),
            "必须恰好触发一个");
        PortTool tool = new(
            new FakeEntry { DeclaredRules = Rules(rule) },
            [TriggerSignal(Conclusion), TriggerSignal(Reason)]);

        JsonElement schema = SchemaOf(Assert.Single(Assert.Single(tool.Functions).Definition.Parameters));
        JsonElement constraint = Assert.Single(schema.GetProperty("constraints").EnumerateArray());

        Assert.Equal("路由互斥", constraint.GetProperty("name").GetString());
        Assert.Equal("必须恰好触发一个", constraint.GetProperty("message").GetString());
        JsonElement expression = constraint.GetProperty("expression").GetProperty("Count");
        Assert.Equal("Exactly", expression.GetProperty("Comparison").GetString());
        Assert.Equal(1, expression.GetProperty("Value").GetInt32());
        JsonElement port = expression.GetProperty("Operands")[0].GetProperty("Port");
        Assert.Equal("结论", port.GetProperty("Name").GetString());
        Assert.Equal("Fired", port.GetProperty("Required").GetString());
        Assert.Equal(
            ["结论", "理由"],
            constraint.GetProperty("ports").EnumerateArray().Select(item => item.GetString()));
    }

    [Fact(DisplayName = "约束表达式递归写出组合与否定")]
    public void Schema_constraint_expression_writes_combinations()
    {
        ExecutionRule rule = new(
            new ExecutionRuleName("嵌套"),
            new ExecutionExpression.All(
            [
                new ExecutionExpression.Port(Conclusion),
                new ExecutionExpression.Any(
                [
                    new ExecutionExpression.Port(Reason, ExecutionTriggerState.Unfired),
                    new ExecutionExpression.Not(new ExecutionExpression.Port(Conclusion)),
                ]),
                new ExecutionExpression.Count(
                    [new ExecutionExpression.Port(Conclusion)],
                    ExecutionComparison.AtLeast,
                    1),
            ]));
        PortTool tool = new(
            new FakeEntry { DeclaredRules = Rules(rule) },
            [TriggerSignal(Conclusion), TriggerSignal(Reason)]);

        JsonElement schema = SchemaOf(Assert.Single(Assert.Single(tool.Functions).Definition.Parameters));
        JsonElement all = Assert.Single(schema.GetProperty("constraints").EnumerateArray())
            .GetProperty("expression")
            .GetProperty("All");
        Assert.Equal(3, all.GetArrayLength());
        Assert.Equal("Fired", all[0].GetProperty("Port").GetProperty("Required").GetString());
        JsonElement any = all[1].GetProperty("Any");
        Assert.Equal("Unfired", any[0].GetProperty("Port").GetProperty("Required").GetString());
        Assert.Equal("结论", any[1].GetProperty("Not").GetProperty("Port").GetProperty("Name").GetString());
        JsonElement count = all[2].GetProperty("Count");
        Assert.Equal("AtLeast", count.GetProperty("Comparison").GetString());
        Assert.Equal(1, count.GetProperty("Value").GetInt32());
    }

    [Fact(DisplayName = "计数约束写成触发位参与同组计数")]
    public void Trigger_requirement_states_a_counting_constraint()
    {
        ExecutionRule counted = new(
            new ExecutionRuleName("二选一"),
            new ExecutionExpression.Count(
                [new ExecutionExpression.Port(Conclusion), new ExecutionExpression.Port(Reason)],
                ExecutionComparison.AtLeast,
                1));
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(counted) }, [TextTrigger(Conclusion), TextTrigger(Reason)]);

        Assert.Equal("触发位参与同组计数，要求至少 1 项成立", Requirement(tool, "结论"));
        Assert.Equal("触发位参与同组计数，要求至少 1 项成立", Requirement(tool, "理由"));
    }

    [Fact(DisplayName = "规则不涉及该端口时没有摘要")]
    public void Trigger_requirement_is_absent_for_an_unconstrained_port()
    {
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(PortRule(Conclusion)) }, [TextTrigger(Conclusion), TextTrigger(Reason)]);

        Assert.Null(Requirement(tool, "理由"));
    }

    [Fact(DisplayName = "不承载触发的端口没有摘要")]
    public void Trigger_requirement_is_absent_on_a_port_without_the_trigger_bit()
    {
        ExecutionRule rule = new(new ExecutionRuleName("结论"), new ExecutionExpression.Port(Conclusion));
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(rule) }, [Port(Conclusion)]);

        Assert.Null(Requirement(tool, "结论"));
    }

    [Fact(DisplayName = "规则要求互相矛盾时没有摘要")]
    public void Trigger_requirement_is_absent_for_contradictory_rules()
    {
        ExecutionRule fires = PortRule(Conclusion);
        ExecutionRule stays = new(
            new ExecutionRuleName("不结论"),
            new ExecutionExpression.Not(new ExecutionExpression.Port(Conclusion)));

        Assert.Null(Requirement(new PortTool(new FakeEntry { DeclaredRules = Rules(fires, stays) }, [TextTrigger(Conclusion)]), "结论"));
    }

    /// <summary>该端口的触发条件摘要，没有写出时为空。</summary>
    private static string? Requirement(PortTool tool, string port)
    {
        JsonElement schema = SchemaOf(Assert.Single(Assert.Single(tool.Functions).Definition.Parameters));
        JsonElement declared = schema.GetProperty("properties").GetProperty(port);

        return declared.TryGetProperty("triggerRequirement", out JsonElement requirement)
            ? requirement.GetString()
            : null;
    }

    private static ExecutionRule PortRule(ExecutionPortName name) =>
        new(new ExecutionRuleName(name.Value), new ExecutionExpression.Port(name));

    private static ExecutionRuleTable Rules(params ExecutionRule[] rules) => new(rules);

    private static ExecutionStatus StatusWithRule(
        ExecutionRule rule,
        ExecutionRuleOutcome outcome,
        params ExecutionRulePortEvaluation[] ports) =>
        new(new ExecutionStepId("节点"), ExecutionState.Running, [], null)
        {
            RuleEvaluations =
            [
                new ExecutionRuleEvaluation(rule.Name, outcome, rule.Message, rule.Expression, ports),
            ],
        };

    private static ExecutionOutputPort Port(ExecutionPortName name) =>
        new(name, ExecutionPortKind.Text, true, false);

    private static ExecutionOutputPort TextTrigger(ExecutionPortName name) =>
        new(name, ExecutionPortKind.Text, true, true);

    private static ExecutionOutputPort TriggerSignal(ExecutionPortName name) =>
        new(name, ExecutionPortKind.Signal, true, true);

    private static ExecutionOutputPort PlainSignal(ExecutionPortName name) =>
        new(name, ExecutionPortKind.Signal, true, false);

    private static IEnumerable<string?> Required(JsonElement schema) =>
        schema.GetProperty("required").EnumerateArray().Select(item => item.GetString());

    private static ExecutionStatus Status(IReadOnlyList<ExecutionPortName> outstanding) =>
        new(new ExecutionStepId("节点"), ExecutionState.Running, outstanding, null);

    private static ToolArguments Given(params (string Name, object? Value)[] values) =>
        new(values.ToDictionary(value => value.Name, value => value.Value));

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

    private sealed class FakeEntry : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => new(
            new ExecutionOwnerId("归属"),
            new ExecutionStepId("节点"),
            new ExecutorIdentity("test.executor"),
            [],
            [],
            [])
        {
            Rules = DeclaredRules,
        };

        /// <summary>本次执行的规则表，未给出时为空。</summary>
        public ExecutionRuleTable? DeclaredRules { get; init; }

        public ExecutionStatus ReadStatus() => Outcome;

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            throw new NotSupportedException();

        public ExecutionStatus Outcome { get; init; } =
            new(new ExecutionStepId("节点"), ExecutionState.Running, [], null);

        public Error? Failure { get; init; }

        public IReadOnlyList<ExecutionOutputValue>? Submitted { get; private set; }

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values)
        {
            Submitted = values;

            return Failure is { } error ? error : Outcome;
        }
    }
}
