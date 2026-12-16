using ErrorOr;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Composition.Tool;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Tool;

/// <summary>配置目录里的工具配置读取：按格式标识查找文件，文件缺失时不产出文档。</summary>
public sealed class ToolConfigDocumentsTests
{
    [Fact(DisplayName = "没有注册格式时返回空文档")]
    public void ReadReturnsNoDocumentWhenNothingIsRegistered()
    {
        ErrorOr<IReadOnlyList<ToolConfigDocument>> read =
            ToolConfigDocuments.Read(
                new ToolConfigFormats(),
                new InMemoryWorkspaceFiles(),
                FixedTestRoot.Of("tool-config-documents-tests"));

        Assert.False(read.IsError);
        Assert.Empty(read.Value);
    }

    [Fact(DisplayName = "文件缺失时不产出文档")]
    public void ReadSkipsAMissingFile()
    {
        ToolConfigFormats formats = new();
        formats.Register(new StubFormat("tools.json"));

        ErrorOr<IReadOnlyList<ToolConfigDocument>> read =
            ToolConfigDocuments.Read(
                formats,
                new InMemoryWorkspaceFiles(),
                FixedTestRoot.Of("tool-config-documents-tests"));

        Assert.False(read.IsError);
        Assert.Empty(read.Value);
    }

    [Fact(DisplayName = "按注册顺序读出文档")]
    public void ReadReturnsDocumentsInRegistrationOrder()
    {
        string directory = FixedTestRoot.Of("tool-config-documents-tests");
        InMemoryWorkspaceFiles files = new();
        files.AddFile(Path.Combine(directory, "a.json"), """{ "Tools": [] }""");
        files.AddFile(Path.Combine(directory, "b.json"), """{ "Tools": [ 1 ] }""");
        ToolConfigFormats formats = new();
        formats.Register(new StubFormat("b.json"));
        formats.Register(new StubFormat("a.json"));

        ErrorOr<IReadOnlyList<ToolConfigDocument>> read =
            ToolConfigDocuments.Read(formats, files, directory);

        Assert.False(read.IsError);
        Assert.Equal(["b.json", "a.json"], read.Value.Select(document => document.FormatId));
        Assert.Equal(
            [Path.Combine(directory, "b.json"), Path.Combine(directory, "a.json")],
            read.Value.Select(document => document.Source));
        Assert.Equal("""{ "Tools": [ 1 ] }""", read.Value[0].Text);
    }

    /// <summary>测试用配置格式，只在读取文档时使用标识。</summary>
    private sealed class StubFormat(string id) : IToolConfigFormat
    {
        /// <summary>本格式的标识。</summary>
        public string Id { get; } = id;

        /// <summary>测试只关心文档读取，不解释内容。</summary>
        public ErrorOr<IReadOnlyList<ConfiguredTool>> Read(ToolConfigDocument document, ToolConfigContext context) =>
            throw new NotSupportedException();
    }
}