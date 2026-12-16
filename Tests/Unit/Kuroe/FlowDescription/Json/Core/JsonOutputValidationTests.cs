using ErrorOr;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using static Kuroe.TestSupport.ErrorAssertions;
using Xunit;

namespace Kuroe.FlowDescription.Json.Tests;

/// <summary>节点输出校验规则的 JSON 绑定：表达式五类形状的往返、空值省略与形状错误的节点作用域报错。</summary>
public sealed class JsonOutputValidationTests
{
    private static readonly JsonNodeFormat Nodes = new();
    private static readonly JsonFlowFormat Flows = new();

    [Fact(DisplayName = "规则表按五类表达式往返读写")]
    public void RulesRoundTripAllExpressionShapes()
    {
        const string nodes = """
            {
              "Nodes": [
                {
                  "Name": "写作",
                  "Kind": "Llm",
                  "Outputs": [{ "Name": "正文" }, { "Name": "结论", "Type": "Signal" }],
                  "OutputValidation": [
                    {
                      "Name": "成稿",
                      "Expression": {
                        "All": [
                          { "Port": "正文" },
                          { "Not": { "Port": { "Name": "结论", "State": "Unfired" } } },
                          { "Count": { "Operands": [{ "Port": "正文" }, { "Port": "结论" }], "Comparison": "AtLeast", "Value": 1 } },
                          { "Any": [{ "Port": "结论" }, { "Port": "正文" }] }
                        ]
                      },
                      "Message": "正文与结论至少交回一项"
                    }
                  ]
                }
              ]
            }
            """;

        IReadOnlyList<NodeDefinitionDescription> parsed = Ok(Nodes.Read(nodes));
        OutputValidationDescription validation = Assert.IsType<OutputValidationDescription>(
            Assert.Single(parsed).OutputValidation);
        OutputRuleDescription rule = Assert.Single(validation.Rules);
        Assert.Equal("成稿", rule.Name);
        Assert.Equal("正文与结论至少交回一项", rule.Message);

        OutputExpressionDescription.All all = Assert.IsType<OutputExpressionDescription.All>(rule.Expression);
        Assert.Equal(4, all.Operands.Count);
        Assert.Equal("正文", Assert.IsType<OutputExpressionDescription.Port>(all.Operands[0]).Name);

        OutputExpressionDescription.Negation not = Assert.IsType<OutputExpressionDescription.Negation>(all.Operands[1]);
        OutputExpressionDescription.Port negated = Assert.IsType<OutputExpressionDescription.Port>(not.Operand);
        Assert.Equal(("结论", TriggerStateDescription.Unfired), (negated.Name, negated.State));

        OutputExpressionDescription.Count count = Assert.IsType<OutputExpressionDescription.Count>(all.Operands[2]);
        Assert.Equal(2, count.Operands.Count);
        Assert.Equal(OutputComparisonDescription.AtLeast, count.Comparison);
        Assert.Equal(1, count.Value);

        Assert.IsType<OutputExpressionDescription.Any>(all.Operands[3]);

        string text = Ok(Nodes.Write(parsed));
        Assert.Contains("\"OutputValidation\"", text);
        Assert.Contains("\"Comparison\": \"AtLeast\"", text);
        Assert.Contains("\"State\": \"Unfired\"", text);
        Assert.DoesNotContain(": null", text);
        Assert.Equal(text, Ok(Nodes.Write(Ok(Nodes.Read(text)))));
    }

    [Fact(DisplayName = "没有规则时不写出规则字段")]
    public void NodesWithoutRulesWriteNoValidationField()
    {
        IReadOnlyList<NodeDefinitionDescription> parsed = Ok(Nodes.Read("""
            { "Nodes": [ { "Name": "计划", "Kind": "Llm", "OutputValidation": [] } ] }
            """));

        Assert.Null(Assert.Single(parsed).OutputValidation);
        Assert.DoesNotContain("OutputValidation", Ok(Nodes.Write(parsed)));
    }

    [Fact(DisplayName = "流程文件的节点同样读写规则")]
    public void FlowNodesRoundTripRules()
    {
        const string flow = """
            {
              "Flows": [ { "Name": "默认", "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
                { "Name": "实施", "Kind": "Llm", "Outputs": [{ "Name": "结论" }],
                  "OutputValidation": [ { "Name": "必交", "Expression": { "Port": "结论" } } ] }
              ] } } ]
            }
            """;

        IReadOnlyList<FlowEntry> parsed = Ok(Flows.Read(flow));
        NodeDefinitionDescription root = Assert.IsType<NodeDefinitionDescription>(Assert.Single(parsed).Root);
        NodeDefinitionDescription implement = Assert.IsType<NodeDefinitionDescription>(Assert.Single(root.Nodes ?? []));
        OutputRuleDescription rule = Assert.Single(Assert.IsType<OutputValidationDescription>(implement.OutputValidation).Rules);
        Assert.Equal("必交", rule.Name);
        Assert.Equal("结论", Assert.IsType<OutputExpressionDescription.Port>(rule.Expression).Name);

        string text = Ok(Flows.Write(parsed));
        Assert.Contains("\"Port\": \"结论\"", text);
        Assert.Equal(text, Ok(Flows.Write(Ok(Flows.Read(text)))));
    }

    [Fact(DisplayName = "引用节点写空规则表按没有规则处理")]
    public void ReferenceNodesAcceptAnEmptyRuleList()
    {
        IReadOnlyList<FlowEntry> parsed = Ok(Flows.Read("""
            {
              "Flows": [ { "Name": "默认", "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
                { "Label": "副本", "Use": "计划", "OutputValidation": [] }
              ] } } ]
            }
            """));

        NodeDefinitionDescription root = Assert.IsType<NodeDefinitionDescription>(Assert.Single(parsed).Root);
        Assert.IsType<NodeReferenceDescription>(Assert.Single(root.Nodes ?? []));
    }

    [Fact(DisplayName = "引用节点不能写规则表")]
    public void ReferenceNodesRejectTheField()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Flows.Read("""
            {
              "Flows": [ { "Name": "默认", "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
                { "Label": "副本", "Use": "计划", "OutputValidation": [ { "Name": "必交", "Expression": { "Port": "结论" } } ] }
              ] } } ]
            }
            """);

        document.AssertErrorsContainCode(FlowErrorCodes.FlowEntry);
    }

    [Fact(DisplayName = "流程文件里的形状错误按流程作用域报出")]
    public void FlowScopeErrorsKeepTheExistingStyle()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Flows.Read("""
            {
              "Flows": [ { "Name": "默认", "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
                { "Name": "实施", "Kind": "Llm", "OutputValidation": [ { "Name": "必交", "Expression": { "All": [] } } ] }
              ] } } ]
            }
            """);

        AssertErrorsAt(
            document.ErrorsOrEmptyList,
            ExpectedError.Node("默认", "实施", "输出校验规则 必交 的 All 至少要写一个表达式。"));
    }

    [Theory(DisplayName = "规则表形状错误按节点作用域报出")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": {} } ] }""", "OutputValidation 必须是规则数组，条目写 Name、Expression 与可选 Message。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ "Port" ] } ] }""", "OutputValidation 的规则条目必须是带 Name 与 Expression 的对象。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Expression": { "Port": "正文" } } ] } ] }""", "输出校验规则 第 1 条 缺少 Name 键。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿" } ] } ] }""", "输出校验规则 成稿 缺少 Expression 键。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Port": "正文" }, "Other": 1 } ] } ] }""", "输出校验规则 成稿 不认识键 Other，条目写 Name、Expression 与 Message。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Port": "正文", "Any": [] } } ] } ] }""", "输出校验规则 成稿 的表达式只写一个键，取 All、Any、Not、Port 或 Count。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Nope": [] } } ] } ] }""", "输出校验规则 成稿 的表达式不认识键 Nope，表达式写 All、Any、Not、Port 或 Count。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "All": [] } } ] } ] }""", "输出校验规则 成稿 的 All 至少要写一个表达式。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "All": { "Port": "正文" } } } ] } ] }""", "输出校验规则 成稿 的 All 必须是表达式数组。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Port": "" } } ] } ] }""", "输出校验规则 成稿 的 Port 必须是输出端口名。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Port": { "Name": "正文", "State": "Sometimes" } } } ] } ] }""", "输出校验规则 成稿 的 Port 的 State 应为 Fired 或 Unfired。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Port": { "Name": "正文", "Mode": "Plain" } } } ] } ] }""", "输出校验规则 成稿 的 Port 不认识键 Mode，只写 Name 与 State。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Count": { "Operands": [{ "Port": "正文" }], "Comparison": "Sometimes", "Value": 1 } } } ] } ] }""", "输出校验规则 成稿 的 Count 的 Comparison 应为 AtLeast、AtMost 或 Exactly。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Count": { "Operands": [{ "Port": "正文" }], "Comparison": "AtLeast", "Value": -1 } } } ] } ] }""", "输出校验规则 成稿 的 Count 的 Value 必须是非负整数。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Count": { "Operands": [{ "Port": "正文" }], "Comparison": "AtLeast" } } } ] } ] }""", "输出校验规则 成稿 的 Count 必须写 Value 键。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Port": "正文" } }, { "Name": "成稿", "Expression": { "Port": "正文" } } ] } ] }""", "OutputValidation 的规则名 成稿 重复。")]
    [InlineData("""{ "Nodes": [ { "Name": "写作", "Kind": "Llm", "OutputValidation": [ { "Name": "成稿", "Expression": { "Port": "正文" }, "Message": 1 } ] } ] }""", "输出校验规则 成稿 的 Message 键必须是提示文本。")]
    public void ReadReportsShapeErrorsInTheNodeScope(string file, string expected)
    {
        ErrorOr<IReadOnlyList<NodeDefinitionDescription>> document = Nodes.Read(file);

        AssertErrorsContain(
            document.ErrorsOrEmptyList,
            ExpectedError.Library("写作", expected));
    }

    private static T Ok<T>(ErrorOr<T> result)
    {
        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));

        return result.Value;
    }
}