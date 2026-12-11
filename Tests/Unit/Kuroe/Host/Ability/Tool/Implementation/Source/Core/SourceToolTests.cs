using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Source.Tests;

/// <summary>导出资料的查阅工具：列出导出目录内的路径与按行号范围读取原文，路径限制在导出目录内。</summary>
public sealed class SourceToolTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
    private readonly InMemoryWorkspaceFiles _files = new();

    [Fact(DisplayName = "列源码目录列出根条目")]
    public void ListSourceDirectory_lists_root_entries()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe", "Tools", "FileTool.cs"), "class A");
        _files.AddFile(Path.Combine(_root, "docs", "usage", "工具扩展.md"), "文档");

        JsonElement data = CallData("ListSourceDirectory");
        JsonElement[] entries = [.. data.GetProperty("entries").EnumerateArray()];

        Assert.Equal("导出目录根", data.GetProperty("path").GetString());
        Assert.Equal(2, entries.Length);
        Assert.Equal("Kuroe", entries[0].GetProperty("name").GetString());
        Assert.Equal("directory", entries[0].GetProperty("type").GetString());
        Assert.Equal("docs", entries[1].GetProperty("name").GetString());
    }

    [Fact(DisplayName = "列源码目录列出子目录条目")]
    public void ListSourceDirectory_lists_subdirectory_entries()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe", "Core", "Kuroe.csproj"), "<Project />");
        _files.AddFile(Path.Combine(_root, "Kuroe", "Core", "Kuroe.cs"), "class A");

        JsonElement data = CallData("ListSourceDirectory", ("path", "Kuroe/Core"));
        string?[] names = [.. data.GetProperty("entries").EnumerateArray()
            .Select(entry => entry.GetProperty("name").GetString())];

        Assert.Equal(["Kuroe.cs", "Kuroe.csproj"], names);
    }

    [Fact(DisplayName = "列源码目录报告空目录")]
    public void ListSourceDirectory_reports_empty_directory()
    {
        _files.AddDirectory(_root);

        JsonElement data = CallData("ListSourceDirectory");

        Assert.Equal(0, data.GetProperty("entries").GetArrayLength());
        Assert.Equal(0, data.GetProperty("totalEntries").GetInt32());
        Assert.False(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "列源码目录报告缺失目录")]
    public void ListSourceDirectory_reports_missing_directory()
    {
        Assert.Contains("不存在", Call("ListSourceDirectory"));
    }

    [Fact(DisplayName = "列源码目录拒绝文件路径")]
    public void ListSourceDirectory_rejects_file_path()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe.cs"), "class A");

        string output = Call("ListSourceDirectory", ("path", "Kuroe.cs"));

        Assert.Contains("是文件", output);
        Assert.Contains("ReadSourceFile", output);
    }

    [Fact(DisplayName = "列源码目录拒绝源码目录之外的路径")]
    public void ListSourceDirectory_rejects_path_outside_source_directory()
    {
        Assert.Contains("不在导出目录内", Call("ListSourceDirectory", ("path", "..")));
    }

    [Fact(DisplayName = "列源码目录按上限截断")]
    public void ListSourceDirectory_truncates_beyond_limit()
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

    [Fact(DisplayName = "读取源码文件按行给出精确范围")]
    public void ReadSourceFile_reads_exact_line_range()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe.cs"), "一\n二\n三\n四\n五\n");

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", "Kuroe.cs"),
            ("from", "2"),
            ("to", "4"));
        JsonElement[] lines = [.. data.GetProperty("lines").EnumerateArray()];

        Assert.Equal(2, data.GetProperty("from").GetInt32());
        Assert.Equal(4, data.GetProperty("to").GetInt32());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
        Assert.Equal([2, 3, 4], lines.Select(line => line.GetProperty("number").GetInt32()));
        Assert.Equal(["二", "三", "四"], lines.Select(line => line.GetProperty("text").GetString()));
        Assert.All(lines, line => Assert.Equal("\n", line.GetProperty("terminator").GetString()));
    }

    [Fact(DisplayName = "读取源码文件保留 CRLF 行终止符")]
    public void ReadSourceFile_preserves_crlf_line_terminators()
    {
        _files.AddFile(Path.Combine(_root, "Kuroe.cs"), "一\r\n二\r\n");

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", "Kuroe.cs"),
            ("from", "1"),
            ("to", "2"));
        JsonElement[] lines = [.. data.GetProperty("lines").EnumerateArray()];

        Assert.Equal(["一", "二"], lines.Select(line => line.GetProperty("text").GetString()));
        Assert.All(lines, line => Assert.Equal("\r\n", line.GetProperty("terminator").GetString()));
    }

    [Fact(DisplayName = "读取源码文件接受源码目录内的绝对路径")]
    public void ReadSourceFile_accepts_absolute_path_inside_source_directory()
    {
        string file = Path.Combine(_root, "Kuroe.cs");
        _files.AddFile(file, "一\n二\n");

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", file),
            ("from", "2"),
            ("to", "2"));
        JsonElement line = Assert.Single(data.GetProperty("lines").EnumerateArray());

        Assert.Equal(2, line.GetProperty("number").GetInt32());
        Assert.Equal("二", line.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取源码文件接受以点开头的名称")]
    public void ReadSourceFile_accepts_name_starting_with_dots()
    {
        _files.AddFile(Path.Combine(_root, "..foo.cs"), "一\n");

        JsonElement data = CallData("ReadSourceFile", ("path", "..foo.cs"));
        JsonElement[] lines = [.. data.GetProperty("lines").EnumerateArray()];

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.Equal([1, 2], lines.Select(line => line.GetProperty("number").GetInt32()));
        Assert.Equal(["一", ""], lines.Select(line => line.GetProperty("text").GetString()));
        Assert.Null(lines[1].GetProperty("terminator").GetString());
    }

    [Fact(DisplayName = "读取源码文件默认读取整个文件并标注末尾")]
    public void ReadSourceFile_defaults_to_the_whole_file_and_notes_file_end()
    {
        _files.AddFile(
            Path.Combine(_root, "长文档.md"),
            string.Concat(Enumerable.Range(1, 60).Select(line => $"L{line}\n")));

        JsonElement data = CallData("ReadSourceFile", ("path", "长文档.md"));
        JsonElement[] lines = [.. data.GetProperty("lines").EnumerateArray()];

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
        Assert.Equal(61, lines.Length);
        Assert.Equal(1, lines[0].GetProperty("number").GetInt32());
        Assert.Equal("L1", lines[0].GetProperty("text").GetString());
        Assert.Equal(61, lines[^1].GetProperty("number").GetInt32());
        Assert.Equal(string.Empty, lines[^1].GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取源码文件按总字符预算截断内容")]
    public void ReadSourceFile_truncates_content_over_the_character_budget()
    {
        _files.AddFile(Path.Combine(_root, "long.cs"), new string('a', 12000));

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", "long.cs"),
            ("maxLineChars", "50000"));
        JsonElement line = Assert.Single(data.GetProperty("lines").EnumerateArray());

        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.Equal(10000, line.GetProperty("text").GetString()?.Length);
        Assert.True(line.GetProperty("truncated").GetBoolean());
        Assert.Null(line.GetProperty("terminator").GetString());
    }

    [Fact(DisplayName = "读取源码文件按默认值截断过长单行")]
    public void ReadSourceFile_truncates_a_long_line_by_default()
    {
        _files.AddFile(Path.Combine(_root, "line.cs"), new string('a', 400));

        JsonElement data = CallData("ReadSourceFile", ("path", "line.cs"), ("to", "1"));
        JsonElement line = Assert.Single(data.GetProperty("lines").EnumerateArray());

        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.Equal(300, line.GetProperty("text").GetString()?.Length);
        Assert.True(line.GetProperty("truncated").GetBoolean());
        Assert.Null(line.GetProperty("terminator").GetString());
    }

    [Fact(DisplayName = "读取源码文件接受读取上限")]
    public void ReadSourceFile_accepts_read_limits()
    {
        _files.AddFile(Path.Combine(_root, "short.cs"), "abcdef");

        JsonElement data = CallData(
            "ReadSourceFile",
            ("path", "short.cs"),
            ("maxChars", "5"),
            ("maxLineChars", "100"));
        JsonElement line = Assert.Single(data.GetProperty("lines").EnumerateArray());

        Assert.Equal("abcde", line.GetProperty("text").GetString());
        Assert.Null(line.GetProperty("terminator").GetString());
        Assert.True(line.GetProperty("truncated").GetBoolean());
        Assert.True(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "读取源码文件拒绝非法读取上限")]
    public void ReadSourceFile_rejects_invalid_read_limits()
    {
        Assert.Contains(
            "maxChars",
            Call("ReadSourceFile", ("path", "a.cs"), ("maxChars", "50001")),
            StringComparison.Ordinal);
        Assert.Contains(
            "maxLineChars",
            Call("ReadSourceFile", ("path", "a.cs"), ("maxLineChars", "0")),
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取源码文件拒绝缺失与非法参数")]
    public void ReadSourceFile_rejects_missing_and_illegal_arguments()
    {
        Assert.Contains("缺少参数 path", Call("ReadSourceFile"));
        Assert.Contains("参数 from 要写成数字", Call("ReadSourceFile", ("path", "a.cs"), ("from", "x")));
        Assert.Contains("from 从 1 起", Call("ReadSourceFile", ("path", "a.cs"), ("from", "0")));
        Assert.Contains("to 不能小于起始行号 from", Call(
            "ReadSourceFile", ("path", "a.cs"), ("from", "5"), ("to", "3")));
    }

    [Fact(DisplayName = "读取源码文件拒绝源码目录之外的路径")]
    public void ReadSourceFile_rejects_path_outside_source_directory()
    {
        string output = Call("ReadSourceFile", ("path", ".."));

        Assert.Contains("不在导出目录内", output);

        string outside = Path.Combine(Path.GetTempPath(), $"kuroe-source-{Guid.NewGuid():N}.cs");
        Assert.Contains("不在导出目录内", Call("ReadSourceFile", ("path", outside)));
    }

    [Fact(DisplayName = "读取源码文件拒绝目录与缺失文件")]
    public void ReadSourceFile_rejects_directory_and_missing_file()
    {
        _files.AddDirectory(Path.Combine(_root, "Kuroe"));

        string directory = Call("ReadSourceFile", ("path", "Kuroe"));

        Assert.Contains("是目录", directory);
        Assert.Contains("ListSourceDirectory", directory);
        Assert.Contains("不存在", Call("ReadSourceFile", ("path", "Kuroe/nope.cs")));
    }

    [Fact(DisplayName = "读取源码文件声明路径与行范围参数")]
    public void ReadSourceFile_declares_path_and_range_parameters()
    {
        ToolDefinition list = ListSourceDirectoryTool.Definition;
        ToolDefinition read = ReadSourceFileTool.Definition;

        JsonElement listProperties = list.InputSchema.Json.GetProperty("properties");
        JsonElement readProperties = read.InputSchema.Json.GetProperty("properties");

        Assert.True(listProperties.TryGetProperty("path", out _));
        Assert.True(readProperties.TryGetProperty("path", out _));
        Assert.True(readProperties.TryGetProperty("from", out _));
        Assert.False(readProperties.TryGetProperty("lineNumbers", out _));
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
