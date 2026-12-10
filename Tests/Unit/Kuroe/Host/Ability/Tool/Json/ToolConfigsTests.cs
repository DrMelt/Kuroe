using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Json.Tests;

/// <summary>工具配置的格式注册与统一装载：注册序、同标识覆盖、跨文档去重与错误收集。</summary>
public sealed class ToolConfigsTests
{
    [Fact(DisplayName = "注册表保持注册顺序")]
    public void Registry_keeps_registration_order()
    {
        ToolConfigFormats formats = new();
        formats.Register(Stub("a"));
        formats.Register(Stub("b"));

        Assert.Equal(["a", "b"], formats.Formats.Select(format => format.Id));
    }

    [Fact(DisplayName = "注册表就地替换同标识格式")]
    public void Registry_replaces_the_same_format_id_in_place()
    {
        ToolConfigFormats formats = new();
        FakeToolConfigFormat first = Stub("a");
        FakeToolConfigFormat second = Stub("A");

        formats.Register(first);
        formats.Register(second);

        Assert.Equal(["A"], formats.Formats.Select(format => format.Id));
        Assert.Same(second, formats.Formats[0]);
    }

    [Fact(DisplayName = "没有注册格式时装载返回空")]
    public void Load_returns_empty_when_nothing_is_registered()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded =
            ToolConfigs.Load(new ToolConfigFormats(), [], new ToolConfigContext("work"));

        Assert.False(loaded.IsError);
        Assert.Empty(loaded.Value);
    }

    [Fact(DisplayName = "装载按文档顺序合并")]
    public void Load_merges_documents_in_order()
    {
        ToolConfigFormats formats = new();
        formats.Register(Stub("a", Tool("a"), Tool("b")));
        formats.Register(Stub("b", Tool("c")));

        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded =
            ToolConfigs.Load(formats, [Document("a"), Document("b")], new ToolConfigContext("work"));

        Assert.False(loaded.IsError);
        Assert.Equal(
            [new ToolPath("a"), new ToolPath("b"), new ToolPath("c")],
            loaded.Value.Select(tool => tool.Definition.Path));
    }

    [Fact(DisplayName = "装载报告跨文档的重复路径")]
    public void Load_reports_duplicate_paths_across_documents()
    {
        ToolConfigFormats formats = new();
        formats.Register(Stub("a", Tool("a")));
        formats.Register(Stub("b", Tool("a"), Tool("b")));

        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded =
            ToolConfigs.Load(formats, [Document("a"), Document("b")], new ToolConfigContext("work"));

        Assert.True(loaded.IsError);
        Assert.Contains(loaded.ErrorsOrEmptyList,
            error => error.Description.Contains("重复", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "装载收集每份文档的错误")]
    public void Load_collects_errors_from_every_document()
    {
        ToolConfigFormats formats = new();
        formats.Register(new FakeToolConfigFormat("a", ToolConfigErrors.Format("a 不是合法的 JSON 形状。")));
        formats.Register(Stub("b", Tool("b")));

        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded =
            ToolConfigs.Load(formats, [Document("a"), Document("b")], new ToolConfigContext("work"));

        Assert.True(loaded.IsError);
        Assert.Contains(loaded.ErrorsOrEmptyList,
            error => error.Description.Contains("不是合法的 JSON 形状", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "装载报告未注册的配置格式")]
    public void Load_reports_an_unregistered_format()
    {
        ErrorOr<IReadOnlyList<ConfiguredTool>> loaded =
            ToolConfigs.Load(new ToolConfigFormats(), [Document("missing")], new ToolConfigContext("work"));

        Assert.True(loaded.IsError);
        Assert.Contains(loaded.ErrorsOrEmptyList,
            error => error.Description.Contains("未注册", StringComparison.Ordinal));
    }

    /// <summary>测试用配置格式。</summary>
    private static FakeToolConfigFormat Stub(string id, params ConfiguredTool[] tools) => new(id, tools);

    /// <summary>测试用配置文档。</summary>
    private static ToolConfigDocument Document(string formatId) => new(formatId, formatId, string.Empty);

    /// <summary>测试用配置工具：定义与配置形态由路径给出，载体没有函数。</summary>
    private static ConfiguredTool Tool(string path) =>
        new(
            new ToolDefinition(new ToolPath(path), "说明", ToolInputSchema.Empty)
            {
                ReturnSchema = ToolReturnSchema.Empty,
            },
            path,
            _ => new FakeTool());

    /// <summary>测试用配置格式：解释结果由构造时给定。</summary>
    private sealed class FakeToolConfigFormat(string id, ErrorOr<IReadOnlyList<ConfiguredTool>> loaded) : IToolConfigFormat
    {
        /// <summary>本格式的标识。</summary>
        public string Id { get; } = id;

        /// <summary>按构造时给定的结果返回。</summary>
        public ErrorOr<IReadOnlyList<ConfiguredTool>> Read(ToolConfigDocument document, ToolConfigContext context) => loaded;
    }

    /// <summary>测试用载体。</summary>
    private sealed class FakeTool : ITool
    {
        /// <summary>本载体的函数声明。</summary>
        public IReadOnlyList<ToolFunction> Functions { get; } = [];
    }
}
