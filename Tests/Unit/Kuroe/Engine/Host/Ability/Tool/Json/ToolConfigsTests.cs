using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Platform;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Json.Tests;

/// <summary>工具配置的格式注册与统一装载：注册序、同标识覆盖、跨文档去重与错误收集。</summary>
public sealed class ToolConfigsTests
{
    [Fact(DisplayName = "注册表保持注册顺序")]
    public void RegistryKeepsRegistrationOrder()
    {
        ToolConfigFormats formats = new();
        formats.Register(Stub("a"));
        formats.Register(Stub("b"));

        Assert.Equal(["a", "b"], formats.Formats.Select(format => format.Id));
    }

    [Fact(DisplayName = "注册表就地替换同标识格式")]
    public void RegistryReplacesTheSameFormatIdInPlace()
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
    public void LoadReturnsEmptyWhenNothingIsRegistered()
    {
        ErrorOr<ToolConfigContent> loaded =
            ToolConfigs.Load(new ToolConfigFormats(), [], new ToolConfigContext("work"));

        Assert.False(loaded.IsError);
        Assert.Empty(loaded.Value.Tools);
        Assert.Empty(loaded.Value.Sections);
    }

    [Fact(DisplayName = "装载按文档顺序合并")]
    public void LoadMergesDocumentsInOrder()
    {
        ToolConfigFormats formats = new();
        formats.Register(Stub("a", Tool("a"), Tool("b")));
        formats.Register(Stub("b", Tool("c")));

        ErrorOr<ToolConfigContent> loaded =
            ToolConfigs.Load(formats, [Document("a"), Document("b")], new ToolConfigContext("work"));

        Assert.False(loaded.IsError);
        Assert.Equal(
            [new ToolPath("a"), new ToolPath("b"), new ToolPath("c")],
            loaded.Value.Tools.Select(tool => tool.Definition.Path));
    }

    [Fact(DisplayName = "装载报告跨文档的重复路径")]
    public void LoadReportsDuplicatePathsAcrossDocuments()
    {
        ToolConfigFormats formats = new();
        formats.Register(Stub("a", Tool("a")));
        formats.Register(Stub("b", Tool("a"), Tool("b")));

        ErrorOr<ToolConfigContent> loaded =
            ToolConfigs.Load(formats, [Document("a"), Document("b")], new ToolConfigContext("work"));

        loaded.AssertErrorsContainCode(ErrorCodes.ToolDuplicate);
    }

    [Fact(DisplayName = "装载收集每份文档的错误")]
    public void LoadCollectsErrorsFromEveryDocument()
    {
        ToolConfigFormats formats = new();
        formats.Register(new FakeToolConfigFormat("a", ToolConfigErrors.Format("a 不是合法的 JSON 形状。")));
        formats.Register(Stub("b", Tool("b")));

        ErrorOr<ToolConfigContent> loaded =
            ToolConfigs.Load(formats, [Document("a"), Document("b")], new ToolConfigContext("work"));

        loaded.AssertErrorsContainCode(ErrorCodes.ToolFormat);
    }

    [Fact(DisplayName = "装载报告未注册的配置格式")]
    public void LoadReportsAnUnregisteredFormat()
    {
        ErrorOr<ToolConfigContent> loaded =
            ToolConfigs.Load(new ToolConfigFormats(), [Document("missing")], new ToolConfigContext("work"));

        loaded.AssertErrorsContainCode(ErrorCodes.ToolFormat);
    }

    [Fact(DisplayName = "装载收集各文档声明的配置段")]
    public void LoadCollectsSectionsFromEveryDocument()
    {
        StubSection first = new("a");
        StubSection second = new("b");
        ToolConfigFormats formats = new();
        formats.Register(new SectionFormat("a", [first]));
        formats.Register(new SectionFormat("b", [second]));

        ErrorOr<ToolConfigContent> loaded =
            ToolConfigs.Load(formats, [Document("a"), Document("b")], new ToolConfigContext("work"));

        Assert.False(loaded.IsError);
        Assert.Equal([first, second], loaded.Value.Sections);
    }

    /// <summary>测试用配置格式。</summary>
    private static FakeToolConfigFormat Stub(string id, params ConfiguredTool[] tools) => new(id, tools);

    /// <summary>测试用配置文档。</summary>
    private static ToolConfigDocument Document(string formatId) => new(formatId, formatId, string.Empty);

    /// <summary>测试用配置工具：定义与配置形态由路径给出，创建函数只用空负载。</summary>
    private static ConfiguredTool Tool(string path)
    {
        ToolDefinition definition = new(new ToolPath(path), "说明", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

        return new(definition, path, _ => ToolFunction.Bind(definition, () => ToolPayload.Empty));
    }

    /// <summary>测试用配置格式：解释结果由构造时给定。</summary>
    private sealed class FakeToolConfigFormat(string id, ErrorOr<IReadOnlyList<ConfiguredTool>> loaded) : IToolConfigFormat
    {
        /// <summary>本格式的标识。</summary>
        public string Id { get; } = id;

        /// <summary>按构造时给定的结果返回。</summary>
        public ErrorOr<ToolConfigContent> Read(ToolConfigDocument document, ToolConfigContext context) =>
            loaded.IsError
                ? loaded.ErrorsOrEmptyList
                : ToolConfigContent.OfTools(loaded.Value);
    }

    /// <summary>测试用配置段。</summary>
    private sealed record StubSection(string Name) : IToolConfigSection;

    /// <summary>只声明配置段的测试用配置格式。</summary>
    private sealed class SectionFormat(string id, IReadOnlyList<IToolConfigSection> sections) : IToolConfigFormat
    {
        /// <summary>本格式的标识。</summary>
        public string Id { get; } = id;

        /// <summary>按构造时给定的配置段返回。</summary>
        public ErrorOr<ToolConfigContent> Read(ToolConfigDocument document, ToolConfigContext context) =>
            new ToolConfigContent([], sections);
    }

}
