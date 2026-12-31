using ErrorOr;
using Kuroe.FlowDescription.Compilation.NodeType;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.FlowDescription.Compilation.Tests.NodeType;

/// <summary>参数字段的描述读取：按字段表转换取值、未知字段与形状不符的报出。</summary>
public sealed class NodeParameterReaderTests
{
    private const string FlowName = "测试";
    private const string NodeLabel = "干活";

    [Fact(DisplayName = "读取按声明形状转换值")]
    public void ReadConvertsValuesByTheDeclaredShape()
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, NodeLabel);

        ParameterNodeType type = Assert.IsType<ParameterNodeType>(ReadParameters(
            [
                ("Text", new FlowValue.Text("展开")),
                ("Texts", new FlowValue.Array([new FlowValue.Text("一"), new FlowValue.Text("二")])),
                ("Number", new FlowValue.Number("5")),
                ("Large", new FlowValue.Number("9007199254740993")),
                ("Flag", new FlowValue.Bool(true)),
            ],
            errors));

        Assert.Empty(errors.Errors);
        TestParameters parameters = Assert.IsType<TestParameters>(type.Parameters);
        Assert.Equal("展开", parameters.Text);
        Assert.Equal(["一", "二"], parameters.Texts);
        Assert.Equal(5, parameters.Number);
        Assert.Equal(9007199254740993L, parameters.Large);
        Assert.True(parameters.Flag);
    }

    [Fact(DisplayName = "读取对缺失字段采用安全默认值")]
    public void ReadTakesSafeDefaultsForMissingFields()
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, NodeLabel);

        ParameterNodeType type = Assert.IsType<ParameterNodeType>(ReadParameters([], errors));

        Assert.Empty(errors.Errors);
        TestParameters parameters = Assert.IsType<TestParameters>(type.Parameters);
        Assert.Null(parameters.Text);
        Assert.Empty(parameters.Texts);
        Assert.Null(parameters.Number);
        Assert.Null(parameters.Large);
        Assert.Null(parameters.Flag);
    }

    [Fact(DisplayName = "读取报告未知字段")]
    public void ReadReportsUnknownFields() =>
        AssertErrors(
            Errors([("Text", new FlowValue.Text("展开")), ("Extra", new FlowValue.Text("多余"))]),
            ExpectedError.Node(FlowName, NodeLabel, "字段 Extra 不属于 Test 节点。"));

    [Fact(DisplayName = "读取报告形状错误的值")]
    public void ReadReportsValuesOfTheWrongShape() =>
        AssertErrors(
            Errors(
                [
                    ("Text", new FlowValue.Number("5")),
                    ("Texts", new FlowValue.Text("一")),
                    ("Number", new FlowValue.Text("五")),
                    ("Flag", new FlowValue.Text("真")),
                ]),
            ExpectedError.Node(FlowName, NodeLabel, "字段 Text 必须是文本。"),
            ExpectedError.Node(FlowName, NodeLabel, "字段 Texts 必须是文本数组。"),
            ExpectedError.Node(FlowName, NodeLabel, "字段 Number 必须是整数。"),
            ExpectedError.Node(FlowName, NodeLabel, "字段 Flag 必须是布尔值。"));

    [Fact(DisplayName = "读取报告非整数的数字")]
    public void ReadReportsNumbersThatAreNotIntegers() =>
        AssertErrors(
            Errors([("Number", new FlowValue.Number("1.5"))]),
            ExpectedError.Node(FlowName, NodeLabel, "字段 Number 必须是整数。"));

    [Fact(DisplayName = "读取报告形状错误的数组项")]
    public void ReadReportsArrayItemsOfTheWrongShape() =>
        AssertErrors(
            Errors([("Texts", new FlowValue.Array([new FlowValue.Number("1"), new FlowValue.Text("一")]))]),
            ExpectedError.Node(FlowName, NodeLabel, "字段 Texts 的元素必须是文本。"));

    private static readonly TestNodeTypeDescription Description = new();

    private static INodeType? ReadParameters(
        (string Name, FlowValue Value)[] entries,
        NodeValidationErrors errors) =>
        NodeParameterReader.Read(
            Description,
            new NodeParameters(entries.ToDictionary(entry => entry.Name, entry => entry.Value)),
            errors.Scope,
            new NodeLabel(NodeLabel),
            errors.Add);

    private static IReadOnlyList<Error> Errors((string Name, FlowValue Value)[] entries)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, NodeLabel);
        ReadParameters(entries, errors);

        return errors.Errors;
    }

    private sealed class TestNodeTypeDescription : INodeTypeDescription
    {
        public NodeKind Kind => TestNodeTypeFactory.Kind;

        public NodeTypeShape Shape { get; } = new();

        public IReadOnlyList<ParameterField> Fields { get; } =
        [
            new("Text", ParameterValueKind.Text),
            new("Texts", ParameterValueKind.Texts),
            new("Number", ParameterValueKind.Number),
            new("Large", ParameterValueKind.Number),
            new("Flag", ParameterValueKind.Boolean),
        ];

        public INodeType Read(IParameterReader values, ValidationMessageHandler fail) =>
            TestNodeTypeFactory.Create(new TestParameters(
                values.Text("Text"),
                values.Texts("Texts"),
                values.GetInt32("Number"),
                values.GetInt64("Large"),
                values.GetBoolean("Flag")));
    }

    private sealed class ParameterNodeType(TestParameters? parameters) : INodeType
    {
        public NodeKind Kind => TestNodeTypeFactory.Kind;

        public NodeTypeShape Shape { get; } = new();

        public TestParameters? Parameters { get; } = parameters;
    }

    private static class TestNodeTypeFactory
    {
        public static NodeKind Kind { get; } = new("Test");

        public static ParameterNodeType Create(TestParameters parameters) => new(parameters);
    }

    private sealed record TestParameters(string? Text, IReadOnlyList<string> Texts, int? Number, long? Large, bool? Flag);
}
