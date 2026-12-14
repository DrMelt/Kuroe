using ErrorOr;
using Kuroe.FlowDescription.Description.Contract;
using Xunit;

namespace Kuroe.FlowDescription.Json.Tests;

/// <summary>流程文件的 JSON 格式：文本到流程描述的映射与写回保真。</summary>
public sealed class JsonFlowFormatTests
{
    private static readonly JsonFlowFormat Format = new();

    [Fact(DisplayName = "读取映射流程根与引用")]
    public void ReadMapsFlowRootAndReference()
    {
        IReadOnlyList<FlowEntry> flows = Ok(Format.Read(Flow));

        NodeDefinitionDescription root = Assert.IsType<NodeDefinitionDescription>(Assert.Single(flows).Root);
        Assert.NotNull(root.Nodes);
        NodeReferenceDescription reference =
            Assert.IsType<NodeReferenceDescription>(Assert.Single(root.Nodes, node => node is NodeReferenceDescription));
        Assert.Equal("副本", reference.Label);
        Assert.Equal("计划", reference.Use);
        Assert.NotNull(reference.Bindings);
        Assert.Equal("@MODEL_NAME", reference.Bindings["MODEL_NAME"]);
    }

    [Fact(DisplayName = "写入保留参数与静态模型")]
    public void WriteKeepsParametersAndStaticModel()
    {
        IReadOnlyList<FlowEntry> flows = Ok(Format.Read(Flow));
        string text = Ok(Format.Write(flows));

        Assert.Contains("\"Prompt\": \"写出计划\"", text);
        Assert.Contains("\"Mode\": \"Constant\"", text);
        Assert.Contains("\"MODEL_NAME\": \"@MODEL_NAME\"", text);
        Assert.Contains("\"Label\": \"副本\"", text);
        Assert.DoesNotContain("\": null", text);

        Assert.Equal(text, Ok(Format.Write(Ok(Format.Read(text)))));
    }

    [Fact(DisplayName = "触发端口类型往返")]
    public void TriggerPortTypesRoundTrip()
    {
        const string flow = """
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
                { "Name": "来源", "Kind": "Llm", "Outputs": [{ "Name": "结论", "Type": "Text", "Mode": "Trigger" }, { "Name": "信号", "Type": "Signal", "Mode": "Trigger" }] },
                { "Name": "下游", "Kind": "Llm", "Inputs": [{ "Name": "结论", "Type": "Text", "Optional": true }, { "Name": "信号", "Type": "Signal", "Optional": true }] }
              ] } } ]
            }
            """;

        IReadOnlyList<FlowEntry> flows = Ok(Format.Read(flow));
        string text = Ok(Format.Write(flows));

        Assert.Contains("\"Mode\": \"Trigger\"", text);
        Assert.Contains("\"Type\": \"Text\"", text);
        Assert.Contains("\"Type\": \"Signal\"", text);
        Assert.Equal(text, Ok(Format.Write(Ok(Format.Read(text)))));
    }

    [Fact(DisplayName = "端口类型名按原样保留，类型注册由装配层判断")]
    public void PortTypeNamesAreKeptAsWritten()
    {
        const string flow = """
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Unregistered" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标", "Type": "unregistered" }] } } ]
            }
            """;

        IReadOnlyList<FlowEntry> flows = Ok(Format.Read(flow));
        FlowEntry documented = Assert.Single(flows);
        NodeDefinitionDescription root = Assert.IsType<NodeDefinitionDescription>(documented.Root);

        Assert.Equal("Unregistered", Assert.Single(documented.StartPorts).Type);
        Assert.Equal("unregistered", Assert.Single(root.Inputs).Type);
    }

    [Fact(DisplayName = "输入可选性与显式触发往返")]
    public void InputOptionalityAndExplicitTriggerRoundTrip()
    {
        const string flow = """
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [
                { "Name": "来源", "Kind": "Llm",
                  "Inputs": [
                    { "Name": "配置", "Type": "Text" },
                    { "Name": "信号", "Type": "Signal", "Optional": true }
                  ],
                  "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                  "Outputs": [
                    { "Name": "结论", "Type": "Text", "Mode": "Trigger" },
                    { "Name": "完成", "Type": "Signal" }
                  ] }
              ] } } ]
            }
            """;

        IReadOnlyList<FlowEntry> flows = Ok(Format.Read(flow));
        NodeDefinitionDescription root = Assert.IsType<NodeDefinitionDescription>(Assert.Single(flows).Root);
        Assert.NotNull(root.Nodes);
        NodeDefinitionDescription source = Assert.IsType<NodeDefinitionDescription>(Assert.Single(root.Nodes));
        InputPortDescription configured = Assert.Single(source.Inputs, port => port.Name == "配置");
        InputPortDescription signal = Assert.Single(source.Inputs, port => port.Name == "信号");
        Assert.Multiple(
            () => Assert.False(configured.Optional),
            () => Assert.True(signal.Optional),
            () => Assert.Equal(PortModeDescription.Trigger, source.Outputs[0].Mode),
            () => Assert.Null(source.Outputs[1].Mode));

        string text = Ok(Format.Write(flows));
        Assert.Multiple(
            () => Assert.Contains("\"Optional\": true", text),
            () => Assert.Contains("\"Mode\": \"Trigger\"", text));
        Assert.DoesNotContain("\"Role\"", text);
        Assert.Equal(text, Ok(Format.Write(Ok(Format.Read(text)))));
    }

    [Fact(DisplayName = "输出条目在所有节点共用值与发布形状")]
    public void OutputEntriesShareValueAndPublishShapeOnAllNodes()
    {
        const string flow = """
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Outputs": [
                { "Name": "配置", "Type": "Text", "Mode": "Constant", "Value": "固定" }
              ], "Nodes": [
                { "Name": "配置节点", "Kind": "Llm", "Bindings": { "MODEL_NAME": "@MODEL_NAME" },
                  "Outputs": [{ "Name": "资料", "Type": "Text" }] }
              ] } } ]
            }
            """;

        IReadOnlyList<FlowEntry> flows = Ok(Format.Read(flow));
        NodeDefinitionDescription root = Assert.IsType<NodeDefinitionDescription>(Assert.Single(flows).Root);
        PortDescription output = Assert.Single(root.Outputs);
        Assert.Equal("固定", output.Value);
        Assert.Equal("Text", output.Type);
        Assert.Equal(PortModeDescription.Constant, output.Mode);

        string text = Ok(Format.Write(flows));
        Assert.Contains("\"Value\": \"固定\"", text);
        Assert.DoesNotContain("\"Ref\"", text);
        Assert.Equal(text, Ok(Format.Write(Ok(Format.Read(text)))));
    }

    [Fact(DisplayName = "读取拒绝节点字段")]
    public void ReadRejectsTheNodesField()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document =
            Format.Read("""{ "Nodes": [ { "Name": "计划", "Kind": "Llm" } ] }""");

        Assert.True(document.IsError);
        Assert.Contains(document.ErrorsOrEmptyList,
            error => error.Description.Contains("流程文件只写 Flows", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "读取拒绝旧的常量字段")]
    public void ReadRejectsTheOldConstantField()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Format.Read("""
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Outputs": [{ "Name": "配置", "Type": "Text", "Constant": true }] } } ]
            }
            """);

        Assert.True(document.IsError);
        Assert.Contains(document.ErrorsOrEmptyList,
            error => error.Description.Contains("输出端口不认识键 Constant"));
    }

    [Fact(DisplayName = "读取拒绝带名称但没有标签的引用")]
    public void ReadRejectsAReferenceWithNameAndWithoutLabel()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Format.Read("""
            { "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Nodes": [ { "Name": "副本", "Use": "计划" } ] } } ] }
            """);

        Assert.True(document.IsError);
        Assert.Contains(document.ErrorsOrEmptyList,
            error => error.Description.Contains("被使用的节点写 Label 区分，不写 Name。"));
    }

    [Fact(DisplayName = "来源条件往返")]
    public void FromConditionRoundTrips()
    {
        const string flow = """
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }], "From": [ { "目标": { "Ref": "@目标", "Condition": "Negative" } } ], "Nodes": [
                { "Name": "实施", "Kind": "Llm", "Inputs": [{ "Name": "结论", "Type": "Signal", "Optional": true }], "From": [ { "结论": { "Ref": "@目标", "Condition": "Negative" } } ] }
              ] } } ]
            }
            """;

        IReadOnlyList<FlowEntry> flows = Ok(Format.Read(flow));
        NodeDefinitionDescription root = Assert.IsType<NodeDefinitionDescription>(Assert.Single(flows).Root);
        FromLinkDescription rootLink = Assert.Single(Assert.Single(root.From).Links);
        Assert.Equal("@目标", rootLink.Ref);
        Assert.Equal(TriggerConditionDescription.Negative, rootLink.Condition);
        NodeDefinitionDescription implement = Assert.IsType<NodeDefinitionDescription>(Assert.Single(root.Nodes ?? []));
        FromLinkDescription link = Assert.Single(Assert.Single(implement.From).Links);
        Assert.Equal("@目标", link.Ref);
        Assert.Equal(TriggerConditionDescription.Negative, link.Condition);

        string text = Ok(Format.Write(flows));
        Assert.Contains("\"Condition\": \"Negative\"", text);
        Assert.Equal(text, Ok(Format.Write(Ok(Format.Read(text)))));
    }

    [Theory]
    [InlineData("Sometimes", Label = "非已知条件词")]
    [InlineData("1", Label = "数字条件一")]
    [InlineData("2", Label = "数字条件二")]
    public void ReadRejectsAnUnknownFromCondition(string condition)
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Format.Read($$"""
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }], "From": [ { "目标": { "Ref": "@目标", "Condition": "{{condition}}" } } ] } } ]
            }
            """);

        Assert.True(document.IsError);
        Assert.Contains(document.ErrorsOrEmptyList,
            error => error.Description.Contains("Condition 应为 Positive 或 Negative", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "读取拒绝绑定条件对象")]
    public void ReadRejectsABindingsConditionObject()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Format.Read("""
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标", "Type": "Text" }], "Bindings": { "目标": { "Ref": "@目标", "Condition": "Negative" } } } } ]
            }
            """);

        Assert.True(document.IsError);
        Assert.Contains(document.ErrorsOrEmptyList,
            error => error.Description.Contains("输入绑定的值只写引用文本", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "读取拒绝没有引用的来源")]
    public void ReadRejectsAFromSourceWithoutRef()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Format.Read("""
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }], "From": [ { "目标": { "Condition": "Negative" } } ] } } ]
            }
            """);

        Assert.True(document.IsError);
        Assert.Contains(document.ErrorsOrEmptyList,
            error => error.Description.Contains("来源对象必须写 Ref 键", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "读取拒绝未知来源键")]
    public void ReadRejectsAnUnknownFromSourceKey()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Format.Read("""
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }], "From": [ { "目标": { "Ref": "@目标", "Other": "值" } } ] } } ]
            }
            """);

        Assert.True(document.IsError);
        Assert.Contains(document.ErrorsOrEmptyList,
            error => error.Description.Contains("不认识键 Other", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "读取拒绝非文本来源条件")]
    public void ReadRejectsANonTextFromCondition()
    {
        ErrorOr<IReadOnlyList<FlowEntry>> document = Format.Read("""
            {
              "Flows": [ { "Name": "默认", "Ports": [{ "Name": "目标", "Type": "Text" }], "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }], "From": [ { "目标": { "Ref": "@目标", "Condition": true } } ] } } ]
            }
            """);

        Assert.True(document.IsError);
        Assert.Contains(document.ErrorsOrEmptyList,
            error => error.Description.Contains("Condition 应为 Positive 或 Negative", StringComparison.Ordinal));
    }

    private static T Ok<T>(ErrorOr<T> result)
    {
        Assert.False(result.IsError, string.Join("；", result.ErrorsOrEmptyList.Select(error => error.Description)));

        return result.Value;
    }

    private const string Flow = """
        {
          "Flows": [
            {
              "Name": "默认",
              "Ports": [ { "Name": "目标", "Type": "Text" }, { "Name": "MODEL_NAME", "Type": "Text", "Mode": "Constant", "Value": "fake" } ],
              "Root": { "Name": "整体", "Kind": "Container", "Inputs": [{ "Name": "目标" }], "From": [ { "目标": "@目标" } ], "Nodes": [
                { "Name": "配置", "Kind": "Llm", "Parameters": { "Prompt": "写出计划" }, "Bindings": { "MODEL_NAME": "@MODEL_NAME" } },
                { "Label": "副本", "Use": "计划", "Bindings": { "MODEL_NAME": "@MODEL_NAME" }, "From": [ { "目标": "@目标" } ] }
              ] }
            }
          ]
        }
        """;
}
