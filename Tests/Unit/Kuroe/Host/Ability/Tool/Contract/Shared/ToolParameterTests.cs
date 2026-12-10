using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tests;

/// <summary>参数形态：每种类型给出自己的 schema、取值、出现判断与展示，路径规则独立于参数声明。</summary>
public sealed class ToolParameterTests
{
    [Fact(DisplayName = "文本参数声明字符串并读取单个值")]
    public void Text_parameter_declares_string_and_reads_a_single_value()
    {
        ToolParameter parameter = ToolParameterFactory.Text(new ToolName("name"), "名字", required: true);
        ToolArguments arguments = Arguments("""{"name": "a"}""");

        IToolTextParameter text = Assert.IsType<IToolTextParameter>(parameter.Shape, exactMatch: false);
        Assert.False(text.IsList);
        Assert.Equal("string", SchemaType(parameter));
        Assert.True(parameter.HasValue(arguments));
        Assert.Equal("name*", ToolParameterLabels.Label(parameter));
        Assert.False(parameter.TryGetDefault(out _));
    }

    [Fact(DisplayName = "文本列表参数声明字符串数组并按非空判断给出")]
    public void Text_list_parameter_declares_string_array_and_requires_a_value()
    {
        ToolParameter parameter = ToolParameterFactory.TextList(new ToolName("files"), "文件");
        ToolArguments given = Arguments("""{"files": ["a", "b"]}""");
        ToolArguments empty = Arguments("""{"files": []}""");

        Assert.True(Assert.IsType<IToolTextParameter>(parameter.Shape, exactMatch: false).IsList);
        Assert.Equal("array", SchemaType(parameter));
        Assert.True(parameter.HasValue(given));
        Assert.False(parameter.HasValue(empty));
        Assert.False(parameter.IsPresent(empty));
        Assert.Equal("files[]", ToolParameterLabels.Label(parameter));
    }

    [Fact(DisplayName = "布尔参数声明布尔与默认值且为假也算出现")]
    public void Flag_parameter_declares_boolean_default_and_counts_false_as_present()
    {
        ToolParameter parameter = ToolParameterFactory.Flag(new ToolName("dry"), "只预演", defaultFlag: false);
        ToolArguments given = Arguments("""{"dry": false}""");
        ToolArguments missing = Arguments("{}");

        Assert.IsType<IToolFlagParameter>(parameter.Shape, exactMatch: false);
        Assert.Equal("boolean", SchemaType(parameter));
        Assert.False(parameter.HasValue(given));
        Assert.True(parameter.IsPresent(given));
        Assert.False(parameter.HasValue(missing));
        Assert.True(parameter.TryGetDefault(out object? value));
        Assert.False(Assert.IsType<bool>(value));
        Assert.Equal("dry", ToolParameterLabels.Label(parameter));
    }

    [Fact(DisplayName = "布尔参数不能声明为必填")]
    public void Flag_parameter_cannot_be_required()
    {
        ToolParameter parameter = ToolParameterFactory.Flag(new ToolName("dry"), "只预演", defaultFlag: false);

        Assert.Throws<ArgumentException>(() => new ToolParameter(
            parameter.Name,
            parameter.Description,
            parameter.Shape,
            required: true));
    }

    [Fact(DisplayName = "schema 参数原样写出声明的 schema")]
    public void Schema_parameter_writes_the_declared_schema_verbatim()
    {
        using JsonDocument document = JsonDocument.Parse("""{"type":"object","properties":{}}""");
        ToolParameter parameter = ToolParameterFactory.Schema(
            new ToolName("payload"),
            "负载",
            ToolParameterSchema.FromJson(document.RootElement.Clone()),
            required: true);

        JsonElement schema = SchemaOf(parameter);

        Assert.Equal("object", schema.GetProperty("type").GetString());
        Assert.Equal(document.RootElement.GetRawText(), schema.GetRawText());
        Assert.Equal("payload*", ToolParameterLabels.Label(parameter));
    }

    [Fact(DisplayName = "JSON 参数按类型元数据声明对象 schema 并读取强类型值")]
    public void Json_parameter_declares_schema_and_reads_a_typed_value()
    {
        ToolParameter parameter = ToolParameterFactory.Json(
            new ToolName("filter"),
            "筛选条件",
            ParameterJson.Default.SearchFilter,
            required: true);
        ToolArguments arguments = Arguments("""{"filter":{"pattern":"a","caseSensitive":true}}""");

        JsonElement schema = SchemaOf(parameter);

        Assert.Equal("object", schema.GetProperty("type").GetString());
        Assert.Equal(
            "匹配模式",
            schema.GetProperty("properties").GetProperty("pattern").GetProperty("description").GetString());

        ErrorOr<SearchFilter?> filter = arguments.Value(
            new ToolName("filter"),
            ParameterJson.Default.SearchFilter);
        Assert.False(filter.IsError);
        Assert.Equal("a", filter.Value?.Pattern);
    }
    [Fact(DisplayName = "JSON 参数读取把缺失与非法值区分")]
    public void Json_parameter_reads_missing_and_rejects_invalid_values()
    {
        ErrorOr<SearchFilter?> missing = Arguments("{}").Value(
            new ToolName("filter"),
            ParameterJson.Default.SearchFilter);
        Assert.False(missing.IsError);
        Assert.Null(missing.Value);

        ErrorOr<SearchFilter?> invalid = Arguments("""{"filter":42}""").Value(
            new ToolName("filter"),
            ParameterJson.Default.SearchFilter);
        Assert.True(invalid.IsError);
        Assert.Contains(
            "参数 filter 不是合法",
            invalid.FirstError.Description,
            StringComparison.Ordinal);
    }
    [Fact(DisplayName = "路径规则保持标量形态解析为绝对路径")]
    public void Path_policy_resolves_a_scalar_to_an_absolute_path()
    {
        string root = Root();
        ToolParameter parameter = ToolParameterFactory.Text(new ToolName("path"), "路径", required: true);
        ToolPathPolicy policy = new([new ToolPathRule(parameter.Name, Access: null)]);
        ToolPathBinding binding = policy.Bind([parameter]).Value;

        ErrorOr<IReadOnlyDictionary<ToolName, object?>> result = binding.Resolve(
            Arguments("""{"path": "a.txt"}"""),
            new ToolPathScope(root, root, "工作目录"));

        Assert.False(result.IsError);
        Assert.Equal(Path.Combine(root, "a.txt"), result.Value[parameter.Name]);
    }

    [Fact(DisplayName = "路径规则按元素解析列表为绝对路径")]
    public void Path_policy_resolves_each_list_element()
    {
        string root = Root();
        ToolParameter parameter = ToolParameterFactory.TextList(new ToolName("paths"), "路径列表");
        ToolPathPolicy policy = new([new ToolPathRule(parameter.Name, Access: null)]);
        ToolPathBinding binding = policy.Bind([parameter]).Value;

        ErrorOr<IReadOnlyDictionary<ToolName, object?>> result = binding.Resolve(
            Arguments("""{"paths": ["a.txt", "b.txt"]}"""),
            new ToolPathScope(root, root, "工作目录"));

        Assert.False(result.IsError);
        Assert.Equal(
            [Path.Combine(root, "a.txt"), Path.Combine(root, "b.txt")],
            Assert.IsType<List<string>>(result.Value[parameter.Name]));
    }

    [Fact(DisplayName = "必填路径参数未给出时拒绝")]
    public void Required_path_parameter_rejects_a_missing_value()
    {
        string root = Root();
        ToolParameter parameter = ToolParameterFactory.Text(new ToolName("path"), "路径", required: true);
        ToolDefinition definition = new(
            new ToolPath("Test"),
            "测试",
            [parameter],
            PathPolicy: new([new ToolPathRule(parameter.Name, Access: null)]))
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        ToolPathBinding binding = definition.Paths.Bind(definition.Parameters).Value;

        ErrorOr<IReadOnlyDictionary<ToolName, object?>> result = ToolCallValidation.Validate(
            definition,
            Arguments("{}"),
            binding,
            new ToolPathScope(root, root, "工作目录"));

        Assert.True(result.IsError);
        Assert.Equal("缺少参数 path。", result.FirstError.Description);
    }

    [Fact(DisplayName = "路径规则只能引用文本或文本列表参数")]
    public void Path_policy_rejects_non_text_parameters()
    {
        ToolParameter parameter = ToolParameterFactory.Json(
            new ToolName("filter"),
            "筛选",
            ParameterJson.Default.SearchFilter);
        ToolPathPolicy policy = new([new ToolPathRule(parameter.Name, Access: null)]);

        ErrorOr<ToolPathBinding> binding = policy.Bind([parameter]);

        Assert.True(binding.IsError);
        Assert.Equal("路径参数 filter 只能是文本或文本列表。", binding.FirstError.Description);
    }

    [Fact(DisplayName = "路径规则重复时绑定失败")]
    public void Path_policy_rejects_duplicate_rules()
    {
        ToolParameter parameter = ToolParameterFactory.Text(new ToolName("path"), "路径");
        ToolPathPolicy policy = new(
        [
            new ToolPathRule(parameter.Name, Access: null),
            new ToolPathRule(parameter.Name, Access: null),
        ]);

        ErrorOr<ToolPathBinding> binding = policy.Bind([parameter]);

        Assert.True(binding.IsError);
        Assert.Equal("路径参数 path 重复。", binding.FirstError.Description);
    }

    [Fact(DisplayName = "路径规则引用未声明参数时绑定失败")]
    public void Path_policy_rejects_an_undeclared_parameter()
    {
        ToolPathPolicy policy = new([new ToolPathRule(new ToolName("path"), Access: null)]);

        ErrorOr<ToolPathBinding> binding = policy.Bind([]);

        Assert.True(binding.IsError);
        Assert.Equal("路径参数 path 未声明。", binding.FirstError.Description);
    }

    [Fact(DisplayName = "可选路径缺省时绑定跳过该参数")]
    public void Path_binding_skips_an_absent_optional_parameter()
    {
        string root = Root();
        ToolParameter parameter = ToolParameterFactory.Text(new ToolName("path"), "路径");
        ToolPathPolicy policy = new([new ToolPathRule(parameter.Name, Access: null)]);
        ToolPathBinding binding = policy.Bind([parameter]).Value;

        ErrorOr<IReadOnlyDictionary<ToolName, object?>> result = binding.Resolve(
            Arguments("{}"),
            new ToolPathScope(root, root, "工作目录"));

        Assert.False(result.IsError);
        Assert.Empty(result.Value);
    }

    /// <summary>参数 schema 的类型字段。</summary>
    private static string SchemaType(ToolParameter parameter) =>
        SchemaOf(parameter).GetProperty("type").GetString() ?? string.Empty;

    /// <summary>写出参数 schema 的属性对象。</summary>
    private static JsonElement SchemaOf(ToolParameter parameter)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartObject();
            writer.WritePropertyName(parameter.Name.Value);
            parameter.WriteSchema(writer);
            writer.WriteEndObject();
        }

        using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

        return document.RootElement.GetProperty(parameter.Name.Value).Clone();
    }

    /// <summary>从 JSON 文本建立调用实参。</summary>
    private static ToolArguments Arguments(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Dictionary<string, object?> values = document.RootElement
            .EnumerateObject()
            .ToDictionary(property => property.Name, property => (object?)property.Value.Clone());

        return new ToolArguments(values);
    }

    /// <summary>临时测试根目录，路径不需要实际存在。</summary>
    private static string Root() => Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    /// <summary>筛选条件。</summary>
    public sealed record SearchFilter(
        [property: Description("匹配模式")] string Pattern,
        bool CaseSensitive);
}

/// <summary>参数 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ToolParameterTests.SearchFilter))]
internal partial class ParameterJson : JsonSerializerContext;
