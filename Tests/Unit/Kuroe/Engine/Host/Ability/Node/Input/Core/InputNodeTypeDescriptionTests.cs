using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Xunit;

namespace Kuroe.Host.Ability.Node.Input.Tests;

/// <summary>输入节点的描述契约：字段表与提问文本的读取。</summary>
public sealed class InputNodeTypeDescriptionTests
{
    private static readonly InputNodeTypeDescription File = new();

    [Fact(DisplayName = "种类是输入节点类型")]
    public void KindIsTheInputNodeType() =>
        Assert.Equal(InputNodeTypes.Name, File.Kind);

    [Fact(DisplayName = "形状是输入类型形状")]
    public void ShapeIsTheInputTypeShape() =>
        Assert.Equal(InputNodeTypes.Shape, File.Shape);

    [Fact(DisplayName = "输入类型字段声明问题文本")]
    public void FieldsDeclareTheQuestionText() =>
        Assert.Equal([new ParameterField("Question", ParameterValueKind.Text)], File.Fields);

    [Fact(DisplayName = "输入类型读取从值构建")]
    public void ReadBuildsTheTypeFromTheValues()
    {
        InputParameters parameters = Declared(File.Read(new Reader("要做什么"), _ => { }));

        Assert.Equal("要做什么", parameters.Question);
    }

    [Fact(DisplayName = "输入类型没有值时读取采用安全默认值")]
    public void ReadWithoutValuesTakesTheSafeDefaults()
    {
        InputParameters parameters = Declared(File.Read(new Reader(), _ => { }));

        Assert.Null(parameters.Question);
    }

    private static InputParameters Declared(INodeType type) =>
        Assert.IsType<InputParameters>(Assert.IsType<InputNodeType>(type).Parameters);

    /// <summary>测试用的参数段取值：按字段名给出本轮内容，未给的字段取安全默认。</summary>
    private sealed class Reader(string? question = null) : IParameterReader
    {
        public bool Has(string name) => false;

        public string? Text(string name) => name == "Question" ? question : null;

        public IReadOnlyList<string> Texts(string name) => [];

        public int? GetInt32(string name) => null;

        public long? GetInt64(string name) => null;

        public bool? GetBoolean(string name) => null;

        public IReadOnlyDictionary<string, string> Mappings(string name) => new Dictionary<string, string>();

        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> MappingMaps(string name) =>
            new Dictionary<string, IReadOnlyDictionary<string, string>>();
    }


}
