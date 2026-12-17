using System.Text.Json;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Source.Tests;

/// <summary>导出资料的查阅工具：列出导出目录内的路径与按行号范围读取原文，路径限制在导出目录内。</summary>
public sealed class SourceToolTests
{
    private readonly string _root = FixedTestRoot.Of("source-tool-tests");
    private readonly InMemoryWorkspaceFiles _files = new();

    [Fact(DisplayName = "列源码目录列出根条目")]
    public void ListSourceDirectoryListsRootEntries()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe", "Tools", "FileTool.cs"), "class A");
        _files.AddFile(Path.Combine(_root, "docs", "usage", "工具扩展.md"), "文档");

        JsonElement data = CallData("ListSourceDirectory");
        JsonElement[] entries = [.. data.GetProperty("entries").EnumerateArray()];

        Assert.Equal(Path.GetFullPath(_root), data.GetProperty("basePath").GetString());
        Assert.Equal(".", data.GetProperty("path").GetString());
        Assert.Equal(2, entries.Length);
        Assert.Equal("Kuroe", entries[0].GetProperty("path").GetString());
        Assert.Equal("directory", entries[0].GetProperty("type").GetString());
        Assert.Equal("docs", entries[1].GetProperty("path").GetString());
    }

    [Fact(DisplayName = "列源码目录列出子目录条目")]
    public void ListSourceDirectoryListsSubdirectoryEntries()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe", "Core", "Kuroe.csproj"), "<Project />");
        _files.AddFile(Path.Combine(_root, "Kuroe", "Core", "Kuroe.cs"), "class A");

        JsonElement data = CallData("ListSourceDirectory", ("path", "Kuroe/Core"));
        string?[] paths = [.. data.GetProperty("entries").EnumerateArray()
            .Select(entry => entry.GetProperty("path").GetString())];

        Assert.Equal(Path.Combine("Kuroe", "Core"), data.GetProperty("path").GetString());
        Assert.Equal(
            [
                Path.Combine("Kuroe", "Core", "Kuroe.cs"),
                Path.Combine("Kuroe", "Core", "Kuroe.csproj"),
            ],
            paths);
    }

    [Fact(DisplayName = "列源码目录报告空目录")]
    public void ListSourceDirectoryReportsEmptyDirectory()
    {
        _files.AddDirectory(_root);

        JsonElement data = CallData("ListSourceDirectory");

        Assert.Equal(0, data.GetProperty("entries").GetArrayLength());
        Assert.Equal(0, data.GetProperty("totalEntries").GetInt32());
        Assert.False(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "列源码目录报告缺失目录")]
    public void ListSourceDirectoryReportsMissingDirectory()
    {
        Assert.Contains("不存在", Call("ListSourceDirectory"));
    }

    [Fact(DisplayName = "列源码目录拒绝文件路径")]
    public void ListSourceDirectoryRejectsFilePath()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe.cs"), "class A");

        string output = Call("ListSourceDirectory", ("path", "Kuroe.cs"));

        Assert.Contains("是文件", output);
        Assert.Contains("ReadSourceFile", output);
    }

    [Fact(DisplayName = "列源码目录拒绝源码目录之外的路径")]
    public void ListSourceDirectoryRejectsPathOutsideSourceDirectory()
    {
        Assert.Contains("不在导出目录内", Call("ListSourceDirectory", ("path", "..")));
    }

    [Fact(DisplayName = "列源码目录按上限截断")]
    public void ListSourceDirectoryTruncatesBeyondLimit()
    {
        for (int index = 1; index <= DirectoryListingLimit.MaxEntries + 1; index++)
        {
            _files.AddFile(Path.Combine(_root, "Kuroe", $"File{index:000}.cs"), "x");
        }

        JsonElement data = CallData("ListSourceDirectory", ("path", "Kuroe"));

        Assert.Equal(DirectoryListingLimit.MaxEntries, data.GetProperty("entries").GetArrayLength());
        Assert.Equal(DirectoryListingLimit.MaxEntries + 1, data.GetProperty("totalEntries").GetInt32());
        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.DoesNotContain(
            $"File{DirectoryListingLimit.MaxEntries + 1:000}.cs",
            data.GetProperty("entries").GetRawText(),
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取源码文件按行号范围给出原文")]
    public void ReadSourceFileReadsExactLineRange()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe.cs"), "一\n二\n三\n四\n五\n");

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", "Kuroe.cs"),
            ("from", "2"),
            ("to", "4"));

        Assert.Equal(2, data.GetProperty("from").GetInt32());
        Assert.Equal(4, data.GetProperty("to").GetInt32());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
        Assert.Equal("二\n三\n四\n", data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取源码文件保留 CRLF 行终止符")]
    public void ReadSourceFilePreservesCrlfLineTerminators()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe.cs"), "一\r\n二\r\n");

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", "Kuroe.cs"),
            ("from", "1"),
            ("to", "2"));

        Assert.Equal("一\r\n二\r\n", data.GetProperty("text").GetString());
        Assert.Equal(2, data.GetProperty("to").GetInt32());
    }

    [Fact(DisplayName = "读取源码文件接受源码目录内的绝对路径")]
    public void ReadSourceFileAcceptsAbsolutePathInsideSourceDirectory()
    {
        string file = Path.Combine(_root, "Kuroe.cs");
        _files.AddFile(file, "一\n二\n");

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", file),
            ("from", "2"),
            ("to", "2"));

        Assert.Equal("二\n", data.GetProperty("text").GetString());
        Assert.Equal(2, data.GetProperty("to").GetInt32());
        Assert.Equal(Path.GetFullPath(_root), data.GetProperty("basePath").GetString());
        Assert.Equal("Kuroe.cs", data.GetProperty("path").GetString());
    }

    [Fact(DisplayName = "读取源码文件接受以点开头的名称")]
    public void ReadSourceFileAcceptsNameStartingWithDots()
    {
        _files.AddFile(Path.Combine(_root, "..foo.cs"), "一\n");

        JsonElement data = CallData("ReadSourceFile", ("path", "..foo.cs"));

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.Equal(1, data.GetProperty("from").GetInt32());
        Assert.Equal(2, data.GetProperty("to").GetInt32());
        Assert.Equal("一\n", data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取源码文件默认读取整个文件并标注末尾")]
    public void ReadSourceFileDefaultsToTheWholeFileAndNotesFileEnd()
    {
        string content = string.Concat(Enumerable.Range(1, 60).Select(line => $"L{line}\n"));
        _files.AddFile(Path.Combine(_root, "长文档.md"), content);

        JsonElement data = CallData("ReadSourceFile", ("path", "长文档.md"));

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
        Assert.Equal(1, data.GetProperty("from").GetInt32());
        Assert.Equal(61, data.GetProperty("to").GetInt32());
        Assert.Equal(content, data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取源码文件空文件时范围为 1")]
    public void ReadSourceFileReportsTheDefaultRangeForAnEmptyFile()
    {
        _files.AddFile(Path.Combine(_root, "empty.cs"), string.Empty);

        JsonElement data = CallData("ReadSourceFile", ("path", "empty.cs"));

        Assert.Equal(1, data.GetProperty("from").GetInt32());
        Assert.Equal(1, data.GetProperty("to").GetInt32());
        Assert.Equal(string.Empty, data.GetProperty("text").GetString());
        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "读取源码文件按总字符预算截断内容")]
    public void ReadSourceFileTruncatesContentOverTheCharacterBudget()
    {
        _files.AddFile(Path.Combine(_root, "long.cs"), new string('a', 12000));

        JsonElement data = CallData("ReadSourceFile", ("path", "long.cs"));

        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.Equal(10000, data.GetProperty("text").GetString()?.Length);
        Assert.Equal(1, data.GetProperty("to").GetInt32());
    }

    [Fact(DisplayName = "读取源码文件接受读取上限")]
    public void ReadSourceFileAcceptsReadLimit()
    {
        _files.AddFile(Path.Combine(_root, "short.cs"), "abcdef");

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", "short.cs"),
            ("maxChars", "5"));

        Assert.Equal("abcde", data.GetProperty("text").GetString());
        Assert.Equal(1, data.GetProperty("to").GetInt32());
        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
    }

    [Fact(DisplayName = "读取源码文件拒绝非法读取上限")]
    public void ReadSourceFileRejectsInvalidReadLimit()
    {
        Assert.Contains(
            "maxChars",
            Call("ReadSourceFile", ("path", "a.cs"), ("maxChars", "50001")),
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取源码文件拒绝缺失与非法参数")]
    public void ReadSourceFileRejectsMissingAndIllegalArguments()
    {
        Assert.Contains("缺少参数 path", Call("ReadSourceFile"));
        string typeError = Call("ReadSourceFile", ("path", "a.cs"), ("from", "x"));
        Assert.Contains("参数 from 要是整数", typeError, StringComparison.Ordinal);
        Assert.Contains("收到 x", typeError, StringComparison.Ordinal);
        Assert.Contains(
            "参数 from 要从 1 起",
            Call("ReadSourceFile", ("path", "a.cs"), ("from", "0")),
            StringComparison.Ordinal);
        Assert.Contains("to 不能小于起始行号 from", Call(
            "ReadSourceFile", ("path", "a.cs"), ("from", "5"), ("to", "3")));
    }

    [Fact(DisplayName = "读取源码文件接受整数实参")]
    public void ReadSourceFileAcceptsNumericArguments()
    {
        _files.AddFile(Path.Combine(_root, "lines.cs"), "一\n二\n三\n四\n五");

        JsonElement data = CallData("ReadSourceFile", ("path", "lines.cs"), ("from", 2), ("to", 4));

        Assert.Equal(2, data.GetProperty("from").GetInt32());
        Assert.Equal(4, data.GetProperty("to").GetInt32());
        Assert.Equal("二\n三\n四\n", data.GetProperty("text").GetString());

        JsonElement limited = CallData(
            "ReadSourceFile",
            ("path", "lines.cs"),
            ("to", 4),
            ("maxChars", 5));

        Assert.Equal("一\n二\n三", limited.GetProperty("text").GetString());
        Assert.True(limited.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "读取源码文件拒绝源码目录之外的路径")]
    public void ReadSourceFileRejectsPathOutsideSourceDirectory()
    {
        string output = Call("ReadSourceFile", ("path", ".."));

        Assert.Contains("不在导出目录内", output);

        string outside = FixedTestRoot.Of("source-outside.cs");
        Assert.Contains("不在导出目录内", Call("ReadSourceFile", ("path", outside)));
    }

    [Fact(DisplayName = "读取源码文件拒绝目录与缺失文件")]
    public void ReadSourceFileRejectsDirectoryAndMissingFile()
    {
        _files.AddDirectory(Path.Combine(_root, "Kuroe"));

        string directory = Call("ReadSourceFile", ("path", "Kuroe"));

        Assert.Contains("是目录", directory);
        Assert.Contains("ListSourceDirectory", directory);
        Assert.Contains("不存在", Call("ReadSourceFile", ("path", "Kuroe/nope.cs")));
    }

    [Fact(DisplayName = "读取源码文件声明路径与行范围参数")]
    public void ReadSourceFileDeclaresPathAndRangeParameters()
    {
        ToolDefinition list = ListSourceDirectoryTool.Definition;
        ToolDefinition read = ReadSourceFileTool.Definition;

        JsonElement listProperties = list.InputSchema.Json.GetProperty("properties");
        JsonElement readProperties = read.InputSchema.Json.GetProperty("properties");

        Assert.True(listProperties.TryGetProperty("path", out _));
        Assert.True(readProperties.TryGetProperty("path", out _));
        Assert.True(readProperties.TryGetProperty("from", out _));
        Assert.True(readProperties.TryGetProperty("maxChars", out _));
        Assert.False(readProperties.TryGetProperty("maxLineChars", out _));
        Assert.False(readProperties.TryGetProperty("lineNumbers", out _));

        foreach (string name in new[] { "from", "to", "maxChars" })
        {
            Assert.Equal("integer", readProperties.GetProperty(name).GetProperty("type").GetString());
        }

        JsonElement data = read.ReturnSchema.Json
            .GetProperty("anyOf")[0]
            .GetProperty("properties")
            .GetProperty("data");

        Assert.Contains("to", data.GetProperty("required").EnumerateArray().Select(value => value.GetString()));
    }

    [Fact(DisplayName = "导出资料返回 schema 都要求基准路径")]
    public void SourceDataSchemasRequireTheBasePath()
    {
        ToolDefinition[] definitions =
        [
            ListSourceDirectoryTool.Definition,
            ReadSourceFileTool.Definition,
        ];

        foreach (ToolDefinition definition in definitions)
        {
            JsonElement data = definition.ReturnSchema.Json
                .GetProperty("anyOf")[0]
                .GetProperty("properties")
                .GetProperty("data");

            Assert.Contains(
                "basePath",
                data.GetProperty("required").EnumerateArray().Select(value => value.GetString()));
        }
    }

    private ToolFunction Function(string name) => name switch
    {
        "ListSourceDirectory" => new ListSourceDirectoryTool(_root, _files).Function,
        "ReadSourceFile" => new ReadSourceFileTool(_root, _files).Function,
        _ => throw new InvalidOperationException($"未知函数 {name}。"),
    };

    private string Call(string name, params (string Key, object? Value)[] args)
    {
        string json = Render(name, args);
        using JsonDocument document = JsonDocument.Parse(json);

        return document.RootElement.TryGetProperty("errors", out JsonElement errors)
            && errors.GetArrayLength() > 0
                ? errors[0].GetProperty("message").GetString() ?? string.Empty
                : json;
    }

    private JsonElement CallData(string name, params (string Key, object? Value)[] args)
    {
        using JsonDocument document = JsonDocument.Parse(Render(name, args));

        return document.RootElement.GetProperty("data").Clone();
    }

    private string Render(string name, params (string Key, object? Value)[] args) =>
        ToolResult.Render(Function(name)
            .Invoke(new ToolCallArguments(args.ToDictionary(pair => pair.Key, pair => pair.Value))));
}
