using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool.Tests;

/// <summary>交回端口产出的工具：说明只写用途，结构 schema 给出端口与形状，回执给出本轮尚缺的端口。</summary>
public sealed class PortToolTests
{
    private static readonly ExecutionPortName Conclusion = new("结论");
    private static readonly ExecutionPortName Reason = new("理由");

    [Fact(DisplayName = "说明陈述目的且不重复端口")]
    public void DescriptionStatesThePurposeWithoutRepeatingPorts()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion), Port(Reason)]);

        ToolFunction function = tool.Function;
        Assert.Equal("提交或覆盖本执行节点命名输出端口的值。", function.Definition.Description);

        JsonElement properties = SchemaOf(function.Definition)
            .GetProperty("properties");
        Assert.True(properties.TryGetProperty("结论", out _));
        Assert.True(properties.TryGetProperty("理由", out _));
    }

    [Fact(DisplayName = "提交渲染已记录与剩余端口")]
    public void SubmitRendersTheRecordedPortsAndTheRemainingOnes()
    {
        FakeEntry submitter = new()
        {
            Outcome = Status([Reason]),
        };
        PortTool tool = new(submitter, [Port(Conclusion), Port(Reason)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": "完成" }""")));

        Assert.False(result.IsError);
        JsonElement data = result.Value.Data;
        Assert.Equal(["结论"], data.GetProperty("recorded").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(["理由"], data.GetProperty("outstanding").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("submit", data.GetProperty("nextAction").GetString());
    }

    [Fact(DisplayName = "提交成功回执带出规则状态")]
    public void SubmitRendersRuleStates()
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

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "继续实施信号": { "trigger": true } }""")));

        Assert.False(result.IsError);
        JsonElement ruleStatus = Assert.Single(result.Value.Data.GetProperty("rules").EnumerateArray());
        Assert.Equal("Satisfied", ruleStatus.GetProperty("outcome").GetString());
        Assert.Equal("Fired", ruleStatus.GetProperty("actual").GetProperty("继续实施信号").GetString());
    }

    [Fact(DisplayName = "顶层键只认声明端口名，trigger 写在顶层按未知端口拒绝")]
    public void SubmitRejectsATopLevelTriggerKeyAsAnUnknownPort()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": "完成", "trigger": false }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("不认识端口 trigger", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("应提交 结论", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "端口名按原文匹配，大小写不同按未知端口拒绝")]
    public void SubmitRejectsACaseDifferentPortName()
    {
        PortTool tool = new(new FakeEntry(),
            [Port(new ExecutionPortName("Trigger"))]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "trigger": "完成" }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("不认识端口 trigger", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("应提交 Trigger", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "声明端口名恰为 trigger 时按普通端口接受")]
    public void SubmitAcceptsAPortNamedTrigger()
    {
        PortTool tool = new(new FakeEntry(),
            [Port(new ExecutionPortName("trigger"))]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "trigger": "完成" }""")));

        Assert.False(result.IsError);
    }

    [Fact(DisplayName = "对象字段按原文匹配，大小写不同按未知键拒绝")]
    public void SubmitRejectsACaseDifferentObjectField()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": { "Text": "完成", "trigger": true } }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("不认识键 Text", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "端口名首尾空白按端口名规则去掉后匹配")]
    public void SubmitNormalizesSurroundingWhitespaceInPortNames()
    {
        FakeEntry submitter = new();
        PortTool tool = new(submitter, [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ " 结论 ": "完成" }""")));

        Assert.False(result.IsError);
        IReadOnlyList<ExecutionOutputValue> submitted = submitter.Submitted
            ?? throw new InvalidOperationException("端口没有提交。");
        Assert.Contains(submitted, value => value.Port == Conclusion);
    }

    [Fact(DisplayName = "去掉首尾空白后同名的端口键按重复提交拒绝")]
    public void SubmitRejectsDuplicatePortNamesAfterNormalization()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": "完成", " 结论 ": "重复" }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("重复提交", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "普通端口不接受 JSON null")]
    public void SubmitRejectsANullPlainPortValue()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": null }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("普通端口只接受文本", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交接受严格触发对象")]
    public void SubmitAcceptsStrictTriggerObjects()
    {
        ExecutionPortName signal = new("信号");
        PortTool tool = new(new FakeEntry(),
        [
            TextTrigger(Conclusion),
            TriggerSignal(signal),
        ]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson",
                """{ "结论": { "text": "完成", "trigger": true }, "信号": { "trigger": false } }""")));

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Data.GetProperty("recorded").GetArrayLength());
        Assert.Equal(0, result.Value.Data.GetProperty("outstanding").GetArrayLength());
    }

    [Fact(DisplayName = "端口说明进入参数 schema")]
    public void PortDescriptionEntersTheParameterSchema()
    {
        ExecutionOutputPort port = new(Conclusion, ExecutionPortKind.Signal, true, true, "完成信号");
        PortTool tool = new(new FakeEntry(), [port]);

        JsonElement schema = SchemaOf(tool.Function.Definition);

        Assert.Equal(
            "完成信号",
            schema.GetProperty("properties").GetProperty("结论").GetProperty("description").GetString());
    }

    [Fact(DisplayName = "触发字段说明只描述字段含义")]
    public void TriggerFieldDescriptionDescribesTheValueOnly()
    {
        PortTool tool = new(new FakeEntry(), [TextTrigger(Conclusion)]);

        JsonElement trigger = SchemaOf(tool.Function.Definition)
            .GetProperty("properties").GetProperty("结论")
            .GetProperty("properties").GetProperty("trigger");

        Assert.Equal("本次产出的触发值", trigger.GetProperty("description").GetString());
    }

    [Fact(DisplayName = "提交拒绝把文本触发端口写成文本")]
    public void SubmitRejectsATextTriggerPortWrittenAsText()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": "完成" }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("取值必须是对象", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝没有触发位的文本触发对象")]
    public void SubmitRejectsATextTriggerObjectWithoutTheTriggerBit()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": { "text": "完成" } }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("对象必须写 trigger", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝把信号触发端口写成布尔")]
    public void SubmitRejectsASignalTriggerPortWrittenAsABoolean()
    {
        ExecutionPortName signal = new("信号");
        PortTool tool = new(new FakeEntry(),
            [TriggerSignal(signal)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "信号": false }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("取值必须是对象", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝没有触发位的信号触发对象")]
    public void SubmitRejectsASignalTriggerObjectWithoutTheTriggerBit()
    {
        ExecutionPortName signal = new("信号");
        PortTool tool = new(new FakeEntry(),
            [TriggerSignal(signal)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "信号": {} }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("对象必须写 trigger", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "定义在参数模式声明端口结构")]
    public void DefinitionDeclaresThePortStructureInTheParameterSchema()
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

        JsonElement schema = SchemaOf(tool.Function.Definition);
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

    [Fact(DisplayName = "没有端口时定义仍给出文本 valuesJson")]
    public void DefinitionOmitsTheParameterSchemaWithoutPorts()
    {
        PortTool withoutPorts = new(new FakeEntry(), null);
        PortTool withEmptyList = new(new FakeEntry(), []);

        Assert.Equal("string", SchemaOf(withoutPorts.Function.Definition).GetProperty("type").GetString());
        Assert.Equal("string", SchemaOf(withEmptyList.Function.Definition).GetProperty("type").GetString());
    }

    [Fact(DisplayName = "提交拒绝没有文本的文本触发对象")]
    public void SubmitRejectsATextTriggerObjectWithoutText()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": { "trigger": true } }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("对象必须写 text", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝非文本的文本值")]
    public void SubmitRejectsANonTextTextValue()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": { "text": 1, "trigger": true } }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("text 必须是文本", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝触发对象中的未知键")]
    public void SubmitRejectsAnUnknownKeyInATriggerObject()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": { "text": "完成", "trigger": true, "其他": 1 } }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("不认识键 其他", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝非布尔的触发位")]
    public void SubmitRejectsANonBooleanTriggerBit()
    {
        ExecutionPortName signal = new("信号");
        PortTool tool = new(new FakeEntry(),
            [TriggerSignal(signal)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "信号": { "trigger": "是" } }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("trigger 必须是 true 或 false", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交拒绝普通文本端口上的对象")]
    public void SubmitRejectsAnObjectOnAPlainTextPort()
    {
        PortTool tool = new(new FakeEntry(), [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": { "text": "完成" } }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("普通端口只接受文本", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "提交从模型读取结构化实参")]
    public void SubmitReadsAStructuredArgumentFromTheModel()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        using JsonDocument document = JsonDocument.Parse("""{ "结论": { "text": "完成", "trigger": true } }""");
        ToolCallArguments arguments = new(new Dictionary<string, object?>
        {
            ["valuesJson"] = document.RootElement.Clone(),
        });

        ErrorOr<ToolPayload> result = tool.Function.Invoke(arguments);

        Assert.False(result.IsError);
        Assert.Single(result.Value.Data.GetProperty("recorded").EnumerateArray());
    }

    [Fact(DisplayName = "提交在恢复后读取字典实参")]
    public void SubmitReadsADictionaryArgumentAfterRestore()
    {
        PortTool tool = new(new FakeEntry(),
            [TextTrigger(Conclusion)]);

        ToolCallArguments arguments = new(new Dictionary<string, object?>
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

        ErrorOr<ToolPayload> result = tool.Function.Invoke(arguments);

        Assert.False(result.IsError);
        Assert.Single(result.Value.Data.GetProperty("recorded").EnumerateArray());
    }

    [Fact(DisplayName = "提交错误返回给模型")]
    public void SubmitErrorIsReturnedToTheModel()
    {
        FakeEntry submitter = new()
        {
            Failure = Error.Validation(ToolErrorCodes.Argument, "端口值不合法。"),
        };
        PortTool tool = new(submitter, [Port(Conclusion)]);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(Given(("valuesJson", """{ "结论": "完成" }""")));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        result.AssertErrorShownContains("端口值不合法。");
    }

    [Fact(DisplayName = "规则要求触发时该端口写出触发条件摘要")]
    public void TriggerRequirementStatesTheFiredDemand()
    {
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(PortRule(Conclusion)) }, [TextTrigger(Conclusion)]);

        Assert.Equal("要求触发", Requirement(tool, "结论"));
    }

    [Fact(DisplayName = "要求不触发时摘要随之改写")]
    public void TriggerRequirementStatesTheUnfiredDemand()
    {
        ExecutionRule unfired = new(
            new ExecutionRuleName("不结论"),
            new ExecutionExpression.Negation(new ExecutionExpression.Port(Conclusion)));
        ExecutionRule withState = new(
            new ExecutionRuleName("结论不触发"),
            new ExecutionExpression.Port(Conclusion, ExecutionTriggerState.Unfired));

        Assert.Equal("要求不触发", Requirement(new PortTool(new FakeEntry { DeclaredRules = Rules(unfired) }, [TextTrigger(Conclusion)]), "结论"));
        Assert.Equal("要求不触发", Requirement(new PortTool(new FakeEntry { DeclaredRules = Rules(withState) }, [TextTrigger(Conclusion)]), "结论"));
    }

    [Fact(DisplayName = "未声明规则时没有触发条件摘要")]
    public void TriggerRequirementIsAbsentWithoutRules()
    {
        PortTool withoutRules = new(new FakeEntry(), [TextTrigger(Conclusion)]);
        PortTool withEmptyRules = new(new FakeEntry { DeclaredRules = ExecutionRuleTable.Empty }, [TextTrigger(Conclusion)]);

        Assert.Null(Requirement(withoutRules, "结论"));
        Assert.Null(Requirement(withEmptyRules, "结论"));
    }

    [Fact(DisplayName = "摘要只陈述触发位要求，不写产出方式与交回要求")]
    public void TriggerRequirementStatesTheTriggerBitOnly()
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
    public void TriggerRequirementLeavesTheRestOfTheSchemaAlone()
    {
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(PortRule(Conclusion)) }, [TextTrigger(Conclusion)]);

        JsonElement schema = SchemaOf(tool.Function.Definition);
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
                tool.Function.Definition.Description));
    }

    [Fact(DisplayName = "规则自动进入交回 schema 约束")]
    public void SchemaListsRuleConstraints()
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

        JsonElement schema = SchemaOf(tool.Function.Definition);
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
    public void SchemaConstraintExpressionWritesCombinations()
    {
        ExecutionRule rule = new(
            new ExecutionRuleName("嵌套"),
            new ExecutionExpression.All(
            [
                new ExecutionExpression.Port(Conclusion),
                new ExecutionExpression.Any(
                [
                    new ExecutionExpression.Port(Reason, ExecutionTriggerState.Unfired),
                    new ExecutionExpression.Negation(new ExecutionExpression.Port(Conclusion)),
                ]),
                new ExecutionExpression.Count(
                    [new ExecutionExpression.Port(Conclusion)],
                    ExecutionComparison.AtLeast,
                    1),
            ]));
        PortTool tool = new(
            new FakeEntry { DeclaredRules = Rules(rule) },
            [TriggerSignal(Conclusion), TriggerSignal(Reason)]);

        JsonElement schema = SchemaOf(tool.Function.Definition);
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
    public void TriggerRequirementStatesACountingConstraint()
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
    public void TriggerRequirementIsAbsentForAnUnconstrainedPort()
    {
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(PortRule(Conclusion)) }, [TextTrigger(Conclusion), TextTrigger(Reason)]);

        Assert.Null(Requirement(tool, "理由"));
    }

    [Fact(DisplayName = "不承载触发的端口没有摘要")]
    public void TriggerRequirementIsAbsentOnAPortWithoutTheTriggerBit()
    {
        ExecutionRule rule = new(new ExecutionRuleName("结论"), new ExecutionExpression.Port(Conclusion));
        PortTool tool = new(new FakeEntry { DeclaredRules = Rules(rule) }, [Port(Conclusion)]);

        Assert.Null(Requirement(tool, "结论"));
    }

    [Fact(DisplayName = "规则要求互相矛盾时没有摘要")]
    public void TriggerRequirementIsAbsentForContradictoryRules()
    {
        ExecutionRule fires = PortRule(Conclusion);
        ExecutionRule stays = new(
            new ExecutionRuleName("不结论"),
            new ExecutionExpression.Negation(new ExecutionExpression.Port(Conclusion)));

        Assert.Null(Requirement(new PortTool(new FakeEntry { DeclaredRules = Rules(fires, stays) }, [TextTrigger(Conclusion)]), "结论"));
    }

    /// <summary>该端口的触发条件摘要，没有写出时为空。</summary>
    private static string? Requirement(PortTool tool, string port)
    {
        JsonElement schema = SchemaOf(tool.Function.Definition);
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

    private static ToolCallArguments Given(params (string Name, object? Value)[] values) =>
        new(values.ToDictionary(value => value.Name, value => value.Value));

    /// <summary>取端口对象的 schema。</summary>
    private static JsonElement SchemaOf(ToolDefinition definition) =>
        definition.InputSchema.Json.GetProperty("properties").GetProperty("valuesJson");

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

        public void AppendEntry(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendContent(string format, string label, string delta)
        {
        }

        public void ReportProgress(string text)
        {
        }
    }
}
