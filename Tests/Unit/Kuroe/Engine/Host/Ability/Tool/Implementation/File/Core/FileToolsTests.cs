using System.Text;
using System.Text.Json;
using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.File.Tests;

/// <summary>工作目录文件访问工具：参数解析、路径准入、结果渲染与读写效果。</summary>
public sealed class FileToolsTests
{
    private static readonly string[] CsNames = ["*.cs"];
    private static readonly string[] TxtNames = ["*.txt"];
    private static readonly string[] TestsDirectory = ["Tests"];
    private static readonly string[] Subdirectory = ["sub"];
    private static readonly string[] ParentPath = [".."];

    private readonly string _root = FixedTestRoot.Of("file-tools-tests");
    private readonly InMemoryWorkspaceFiles _files = new();
    private static readonly string[] stringArray1 = ["Source"];
    private static readonly string[] stringArray0 = [" "];
    private static readonly string[] stringArray = ["Source"];

    [Fact(DisplayName = "读取默认读取整个文件并标注文件末尾")]
    public void ReadFileDefaultsToTheWholeFileAndNotesFileEnd()
    {
        _files.AddFile(PathOf("hello.txt"), "你好，工作目录！\n第二行");

        JsonElement data = CallData("ReadFile", ("path", "hello.txt"));

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.Equal(1, data.GetProperty("from").GetInt32());
        Assert.Equal(2, data.GetProperty("to").GetInt32());
        Assert.Equal("你好，工作目录！\n第二行", data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取保留 CRLF 行终止符")]
    public void ReadFilePreservesCrlfLineTerminators()
    {
        _files.AddFile(PathOf("crlf.txt"), "一\r\n二\r\n");

        JsonElement data = CallData("ReadFile", ("path", "crlf.txt"), ("from", "1"), ("to", "2"));

        Assert.Equal("一\r\n二\r\n", data.GetProperty("text").GetString());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
    }

    [Fact(DisplayName = "读取保留混合行终止符")]
    public void ReadFileKeepsMixedLineTerminators()
    {
        _files.AddFile(PathOf("raw.txt"), "一\r\n二\r三\n四");

        JsonElement data = CallData("ReadFile", ("path", "raw.txt"));

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.Equal("一\r\n二\r三\n四", data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取拒绝缺少路径参数")]
    public void ReadFileRejectsMissingPathArgument()
    {
        Assert.Contains("缺少参数 path", Call("ReadFile"));
    }

    [Fact(DisplayName = "文件工具读取拒绝缺失文件")]
    public void ReadFileRejectsMissingFile()
    {
        Assert.Contains("不存在", Call("ReadFile", ("path", "nope.txt")));
    }

    [Fact(DisplayName = "读取拒绝目录")]
    public void ReadFileRejectsDirectory()
    {
        _files.AddDirectory(PathOf("dir"));

        string output = Call("ReadFile", ("path", "dir"));

        Assert.Contains("是目录", output);
        Assert.Contains("ListDirectory", output);
    }

    [Fact(DisplayName = "读取拒绝越出工作目录的路径")]
    public void ReadFileRejectsPathEscapingWorkingDirectory()
    {
        string relative = Path.Combine(_root, "..", "..", "outside.txt");

        string output = Call("ReadFile", ("path", relative));

        Assert.Contains("不在工作路径内", output);
    }

    [Fact(DisplayName = "读取拒绝越出工作路径的工作区路径")]
    public void ReadFileRejectsAWorkspacePathOutsideTheWorkingPath()
    {
        _files.AddFile(PathOf("outside.txt"), "内容");

        ExecutionPortName port = new("root");
        ToolContext context = new(
            new FixedPortAccess(port, PathOf("sub")),
            new Dictionary<string, IReadOnlyDictionary<string, ExecutionPortName>>
            {
                ["file/read/ReadFile"] = new Dictionary<string, ExecutionPortName>
                {
                    [PathVariables.RootName] = port,
                },
            },
            new UnusedEntry(),
            1,
            1,
            [new ToolPath("file/read/ReadFile")]);

        string output = ToolResult.Render(new ReadFileTool(context.For("file/read/ReadFile"), _root, _files)
            .Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["path"] = "../outside.txt" })));

        Assert.Contains("不在工作路径内", output);
    }

    [Fact(DisplayName = "读取按文件工具的工作路径解析相对路径")]
    public void ReadFileResolvesRelativePathsAgainstTheDefinedWorkingPath()
    {
        _files.AddFile(PathOf(Path.Combine("sub", "inside.txt")), "子目录内容");
        _files.AddFile(PathOf("outside.txt"), "工作路径外内容");
        ReadFileTool tool = new(new FileScope(ResolvedPath.FromAbsolute(Path.Combine(_root, "sub")), "工作路径", _files));

        string inside = ToolResult.Render(tool
            .Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["path"] = "inside.txt" })));
        string outside = ToolResult.Render(tool
            .Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["path"] = "../outside.txt" })));

        Assert.Contains("子目录内容", inside);
        Assert.Contains("不在工作路径内", outside);
    }

    [Fact(DisplayName = "读取截断超出默认总上限的内容")]
    public void ReadFileTruncatesContentBeyondTheDefaultTotalLimit()
    {
        _files.AddFile(
            PathOf("long.txt"),
            string.Concat(Enumerable.Repeat($"{new string('a', 200)}\n", 60)));

        JsonElement data = CallData("ReadFile", ("path", "long.txt"), ("to", "60"));

        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.Equal(50, data.GetProperty("to").GetInt32());
        Assert.Equal(ReadLimits.DefaultCharacters, data.GetProperty("text").GetString()?.Length);
    }

    [Fact(DisplayName = "读取使用总字符上限")]
    public void ReadFileUsesMaxChars()
    {
        _files.AddFile(PathOf("line.txt"), "abcdef");

        JsonElement data = CallData(
            "ReadFile",
            ("path", "line.txt"),
            ("to", "1"),
            ("maxChars", "5"));

        Assert.Equal("abcde", data.GetProperty("text").GetString());
        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
    }

    [Fact(DisplayName = "读取接受最大总上限")]
    public void ReadFileAcceptsTheMaximumTotalLimit()
    {
        _files.AddFile(PathOf("short.txt"), "内容");

        JsonElement data = CallData(
            "ReadFile",
            ("path", "short.txt"),
            ("maxChars", "50000"));

        Assert.Equal("内容", data.GetProperty("text").GetString());
        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
    }

    [Theory(DisplayName = "读取拒绝非法的最大字符数并给出非法说明")]
    [InlineData(0, "maxChars", Label = "最大字符为零")]
    [InlineData(50001, "maxChars", Label = "最大字符超上限")]
    public void ReadFileRejectsInvalidLimits(int value, string expected)
    {
        string output = Call("ReadFile", ("path", "a.txt"), ("maxChars", value));

        Assert.Contains(expected, output, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取读取精确行范围")]
    public void ReadFileReadsExactLineRange()
    {
        _files.AddFile(PathOf("lines.txt"), "一\n二\n三\n四\n五\n");

        JsonElement data = CallData("ReadFile", ("path", "lines.txt"), ("from", "2"), ("to", "4"));

        Assert.Equal(2, data.GetProperty("from").GetInt32());
        Assert.Equal(4, data.GetProperty("to").GetInt32());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
        Assert.Equal("二\n三\n四\n", data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取默认读取整个文件")]
    public void ReadFileDefaultsToTheWholeFile()
    {
        string content = string.Concat(Enumerable.Range(1, 60).Select(line => $"L{line}\n"));
        _files.AddFile(PathOf("many.txt"), content);

        JsonElement data = CallData("ReadFile", ("path", "many.txt"));

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
        Assert.Equal(1, data.GetProperty("from").GetInt32());
        Assert.Equal(61, data.GetProperty("to").GetInt32());
        Assert.Equal(content, data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取容忍超出文件末尾的结束行")]
    public void ReadFileToleratesToBeyondFileEnd()
    {
        _files.AddFile(PathOf("few.txt"), "一\n二\n");

        JsonElement data = CallData("ReadFile", ("path", "few.txt"), ("to", "100"));

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.Equal(3, data.GetProperty("to").GetInt32());
        Assert.Equal("一\n二\n", data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取拒绝超出文件末尾的起始行")]
    public void ReadFileRejectsFromBeyondFileEnd()
    {
        _files.AddFile(PathOf("few.txt"), "一\n二\n");

        string output = Call("ReadFile", ("path", "few.txt"), ("from", "4"), ("to", "20"));

        Assert.Contains("超出文件长度", output);
    }

    [Fact(DisplayName = "读取拒绝结束行小于起始行")]
    public void ReadFileRejectsToBelowFrom()
    {
        string output = Call("ReadFile", ("path", "a.txt"), ("from", "5"), ("to", "3"));

        Assert.Contains("to 不能小于", output);
    }

    [Fact(DisplayName = "读取拒绝非整数行号")]
    public void ReadFileRejectsNonIntegerLineNumbers()
    {
        string from = Call("ReadFile", ("path", "a.txt"), ("from", "x"));
        string to = Call("ReadFile", ("path", "a.txt"), ("to", "x"));
        string empty = Call("ReadFile", ("path", "a.txt"), ("from", ""));

        Assert.Contains("参数 from 要是整数", from, StringComparison.Ordinal);
        Assert.Contains("收到 x", from, StringComparison.Ordinal);
        Assert.DoesNotContain("System.", from, StringComparison.Ordinal);
        Assert.Contains("参数 to 要是整数", to, StringComparison.Ordinal);
        Assert.Contains("参数 from 要是整数", empty, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取与列目录拒绝非整数的数值参数")]
    public void NumericParametersAreRejectedWhenNotIntegers()
    {
        string maxChars = Call("ReadFile", ("path", "a.txt"), ("maxChars", "x"));
        string tail = Call("ReadFile", ("path", "a.txt"), ("tail", "x"));
        string depth = Call("ListDirectory", ("depth", "x"));

        Assert.Contains("参数 maxChars 要是整数", maxChars, StringComparison.Ordinal);
        Assert.Contains("参数 tail 要是整数", tail, StringComparison.Ordinal);
        Assert.Contains("参数 depth 要是整数", depth, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取拒绝非正尾部行数")]
    public void ReadFileRejectsNonPositiveTail()
    {
        string output = Call("ReadFile", ("path", "a.txt"), ("tail", 0));

        Assert.Contains("参数 tail 要大于 0", output, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取接受整数行号与整数上限")]
    public void ReadFileAcceptsNumericLineNumbersAndLimits()
    {
        _files.AddFile(PathOf("lines.txt"), "一\n二\n三\n四\n五");

        JsonElement range = CallData("ReadFile", ("path", "lines.txt"), ("from", 2), ("to", 4));
        JsonElement limited = CallData("ReadFile", ("path", "lines.txt"), ("to", 4), ("maxChars", 5));
        JsonElement tail = CallData("ReadFile", ("path", "lines.txt"), ("tail", 2));

        Assert.Equal(2, range.GetProperty("from").GetInt32());
        Assert.Equal(4, range.GetProperty("to").GetInt32());
        Assert.Equal("二\n三\n四\n", range.GetProperty("text").GetString());
        Assert.Equal("一\n二\n三", limited.GetProperty("text").GetString());
        Assert.True(limited.GetProperty("truncated").GetBoolean());
        Assert.Equal(4, tail.GetProperty("from").GetInt32());
        Assert.Equal(5, tail.GetProperty("to").GetInt32());
        Assert.Equal("四\n五", tail.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取拒绝小于一的起始行")]
    public void ReadFileRejectsFromBelowOne()
    {
        string output = Call("ReadFile", ("path", "a.txt"), ("from", "0"));

        Assert.Contains("参数 from 要从 1 起", output, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "读取尾部返回最后几行与真实行号")]
    public void ReadFileTailReturnsTheLastLinesWithActualLineNumbers()
    {
        _files.AddFile(PathOf("a.txt"), "一\n二\n三\n四");

        JsonElement data = CallData("ReadFile", ("path", "a.txt"), ("tail", "2"));

        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
        Assert.Equal(3, data.GetProperty("from").GetInt32());
        Assert.Equal(4, data.GetProperty("to").GetInt32());
        Assert.Equal("三\n四", data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取尾部超过字符上限时省略更早的行")]
    public void ReadFileTailOmitsEarlierLinesBeforeTheCharacterLimit()
    {
        _files.AddFile(PathOf("a.txt"), "一\n二\n三");

        JsonElement fits = CallData("ReadFile", ("path", "a.txt"), ("tail", "3"), ("maxChars", "5"));
        JsonElement omitted = CallData("ReadFile", ("path", "a.txt"), ("tail", "3"), ("maxChars", "2"));

        Assert.False(fits.GetProperty("truncated").GetBoolean());
        Assert.Equal(1, fits.GetProperty("from").GetInt32());
        Assert.Equal(3, fits.GetProperty("to").GetInt32());
        Assert.Equal("一\n二\n三", fits.GetProperty("text").GetString());
        Assert.True(omitted.GetProperty("truncated").GetBoolean());
        Assert.Equal(3, omitted.GetProperty("from").GetInt32());
        Assert.Equal(3, omitted.GetProperty("to").GetInt32());
        Assert.Equal("三", omitted.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "读取尾部与起始行互斥")]
    public void ReadFileRejectsTailWithFrom()
    {
        _files.AddFile(PathOf("a.txt"), "一\n二");

        string output = Call("ReadFile", ("path", "a.txt"), ("from", "1"), ("tail", "1"));

        Assert.Contains("只能给出一个", output);
    }

    [Fact(DisplayName = "读取空文件时范围为 1")]
    public void ReadFileReportsTheDefaultRangeForAnEmptyFile()
    {
        _files.AddFile(PathOf("empty.txt"), string.Empty);

        JsonElement data = CallData("ReadFile", ("path", "empty.txt"));

        Assert.Equal(1, data.GetProperty("from").GetInt32());
        Assert.Equal(1, data.GetProperty("to").GetInt32());
        Assert.Equal(string.Empty, data.GetProperty("text").GetString());
        Assert.True(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "读取空文件的第一行时没有超出文件尾")]
    public void ReadFileReadsTheEmptyLineOfAnEmptyFile()
    {
        _files.AddFile(PathOf("empty.txt"), string.Empty);

        JsonElement data = CallData("ReadFile", ("path", "empty.txt"), ("to", "1"));

        Assert.Equal(1, data.GetProperty("from").GetInt32());
        Assert.Equal(1, data.GetProperty("to").GetInt32());
        Assert.Equal(string.Empty, data.GetProperty("text").GetString());
        Assert.False(data.GetProperty("toBeyondEnd").GetBoolean());
        Assert.False(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "搜索按文件分组匹配并给出行号")]
    public void SearchTextGroupsMatchesByFileWithNumberedLines()
    {
        _files.AddFile(
            PathOf("a.txt"),
            string.Join('\n', Enumerable.Range(1, 12).Select(line => line is 3 or 12 ? "needle" : $"L{line}")));
        _files.AddFile(PathOf("sub/b.txt"), "one\ntwo\nneedle");

        JsonElement data = SearchData(("pattern", "needle"));
        JsonElement[] matches = Matches(data);

        Assert.Equal(3, matches.Length);
        Assert.Equal(
            ["a.txt", "a.txt", Path.Combine("sub", "b.txt")],
            MatchPaths(data));
        Assert.Equal([3, 12, 3], MatchLines(data));
        Assert.All(matches, match => Assert.Equal("needle", match.GetProperty("text").GetString()));
    }

    [Fact(DisplayName = "搜索统计每行的每个匹配")]
    public void SearchTextCountsEachOccurrenceOnALine()
    {
        _files.AddFile(PathOf("a.txt"), "needle needle");

        JsonElement data = SearchData(("pattern", "needle"));
        JsonElement[] matches = Matches(data);

        Assert.Equal(2, matches.Length);
        Assert.All(matches, match => Assert.Equal("needle", match.GetProperty("text").GetString()));
        Assert.Equal([0, 7], matches.Select(match => match.GetProperty("offset").GetInt32()));
    }

    [Fact(DisplayName = "文件工具搜索按范围与名称过滤")]
    public void SearchTextFiltersByScopeAndName()
    {
        _files.AddFile(PathOf("Source/a.cs"), "needle");
        _files.AddFile(PathOf("Source/b.md"), "needle");
        _files.AddFile(PathOf("Tests/c.cs"), "needle");
        string[] paths = ["Source"];

        JsonElement data = SearchData(
            ("pattern", "needle"),
            ("paths", paths),
            ("include", CsNames));

        Assert.Equal([Path.Combine("Source", "a.cs")], MatchPaths(data));
    }

    [Fact(DisplayName = "搜索排除名称命中的目录子树")]
    public void SearchTextExcludesADirectorySubtree()
    {
        _files.AddFile(PathOf("Tests/a.cs"), "needle");
        _files.AddFile(PathOf("Source/b.cs"), "needle");

        JsonElement data = SearchData(("pattern", "needle"), ("exclude", TestsDirectory));

        Assert.Equal([Path.Combine("Source", "b.cs")], MatchPaths(data));
    }

    [Fact(DisplayName = "搜索每个文件只返回首个匹配行")]
    public void SearchTextFirstPerFileReturnsOneLinePerFile()
    {
        _files.AddFile(PathOf("a.txt"), "needle\nneedle");
        _files.AddFile(PathOf("b.txt"), "needle\nneedle");

        JsonElement data = SearchData(("pattern", "needle"), ("firstPerFile", true));
        JsonElement[] matches = Matches(data);

        Assert.Equal(2, matches.Length);
        Assert.Equal([1, 1], MatchLines(data));
    }

    [Fact(DisplayName = "搜索拒绝唯一匹配与每文件首个匹配同时使用")]
    public void SearchTextRejectsUniqueWithFirstPerFile()
    {
        string output = Call("SearchText", ("pattern", "needle"), ("unique", true), ("firstPerFile", true));

        Assert.Contains("只能给出一个", output);
    }

    [Fact(DisplayName = "搜索区分大小写并接受内联大小写选项")]
    public void SearchTextIsCaseSensitiveAndAcceptsInlineRegexCase()
    {
        _files.AddFile(PathOf("a.txt"), "Needle");

        JsonElement missing = SearchData(("pattern", "needle"));
        JsonElement matched = SearchData(("pattern", "(?i)needle"), ("regex", true));

        Assert.Equal(0, missing.GetProperty("matches").GetArrayLength());
        JsonElement match = Assert.Single(Matches(matched));
        Assert.Equal("Needle", match.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "搜索拒绝空模式")]
    public void SearchTextRejectsEmptyPattern()
    {
        Assert.Contains("pattern", Call("SearchText", ("pattern", "")));
    }

    [Fact(DisplayName = "文件工具搜索接受空白模式")]
    public void SearchTextAcceptsAWhitespacePattern()
    {
        _files.AddFile(PathOf("a.txt"), "a b");

        JsonElement data = SearchData(("pattern", " "));
        JsonElement match = Assert.Single(Matches(data));

        Assert.Equal(" ", match.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "搜索接受正则模式")]
    public void SearchTextAcceptsARegexPattern()
    {
        _files.AddFile(PathOf("a.txt"), "L1\nL22");

        JsonElement data = SearchData(("pattern", "(?m)^L\\d+$"), ("regex", true));

        Assert.Equal([1, 2], MatchLines(data));
        Assert.Equal(["L1", "L22"], MatchTexts(data));
    }

    [Fact(DisplayName = "搜索拒绝非法正则")]
    public void SearchTextRejectsAnInvalidRegex()
    {
        _files.AddFile(PathOf("a.txt"), "text");

        string output = Call("SearchText", ("pattern", "("), ("regex", true));

        Assert.Contains("pattern", output);
    }

    [Fact(DisplayName = "搜索拒绝越出工作目录的路径")]
    public void SearchTextRejectsPathEscapingWorkingDirectory()
    {
        string output = Call("SearchText", ("pattern", "x"), ("paths", ParentPath));

        Assert.Contains("不在工作路径内", output);
    }

    [Fact(DisplayName = "文件工具搜索跳过禁止目录")]
    public void SearchTextSkipsDeniedDirectories()
    {
        _files.AddFile(PathOf(".kuroe/catalog.json"), "needle");
        _files.AddFile(PathOf("visible.txt"), "needle");

        JsonElement data = SearchData(("pattern", "needle"));

        Assert.Equal(["visible.txt"], MatchPaths(data));
    }

    [Fact(DisplayName = "范围为空时搜索报告没有文件")]
    public void SearchTextReportsNoFileWhenScopeIsEmpty()
    {
        _files.AddDirectory(_root);

        JsonElement data = SearchData(("pattern", "needle"));

        Assert.Equal(0, data.GetProperty("scannedFiles").GetInt32());
        Assert.Equal(0, data.GetProperty("matches").GetArrayLength());
    }

    [Fact(DisplayName = "搜索接受路径列表")]
    public void SearchTextAcceptsAPathList()
    {
        _files.AddFile(PathOf("Source/a.txt"), "needle");
        _files.AddFile(PathOf("b.md"), "needle");

        JsonElement data = SearchData(("pattern", "needle"), ("paths", stringArray));

        Assert.Equal([Path.Combine("Source", "a.txt")], MatchPaths(data));
    }

    [Fact(DisplayName = "搜索拒绝空白路径")]
    public void SearchTextRejectsABlankPath()
    {
        string output = Call("SearchText", ("pattern", "needle"), ("paths", stringArray0));

        Assert.Contains("paths", output);
        Assert.Contains("不能为空", output);
    }

    [Fact(DisplayName = "搜索按字符上限截断匹配内容")]
    public void SearchTextTruncatesMatchTextAtTheCharacterLimit()
    {
        _files.AddFile(
            PathOf("long.txt"),
            string.Join('\n', Enumerable.Range(1, 12).Select(_ => $"needle{new string('a', 995)}")));

        JsonElement data = SearchData(("pattern", "needle.*"), ("regex", true));
        JsonElement match = Matches(data)[0];

        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.Equal(1000, match.GetProperty("text").GetString()?.Length);
        Assert.Equal(1001, match.GetProperty("length").GetInt32());
        Assert.Equal(0, match.GetProperty("offset").GetInt32());
        Assert.True(match.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "搜索最多返回 50 个匹配并标记截断")]
    public void SearchTextReturnsAtMostFiftyMatches()
    {
        _files.AddFile(
            PathOf("a.txt"),
            string.Join('\n', Enumerable.Range(1, 60).Select(_ => "needle")));
        _files.AddFile(PathOf("b.txt"), "needle");

        JsonElement data = SearchData(("pattern", "needle"));

        Assert.Equal(50, Matches(data).Length);
        Assert.Equal(1, data.GetProperty("scannedFiles").GetInt32());
        Assert.True(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "搜索恰好 50 个匹配时不标记截断")]
    public void SearchTextDoesNotTruncateAtExactlyFiftyMatches()
    {
        _files.AddFile(
            PathOf("a.txt"),
            string.Join('\n', Enumerable.Range(1, 50).Select(_ => "needle")));

        JsonElement data = SearchData(("pattern", "needle"));

        Assert.Equal(50, Matches(data).Length);
        Assert.False(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "匹配达到上限时搜索不标记截断")]
    public void SearchTextDoesNotMarkAMatchAtTheDisplayLimit()
    {
        string line = $"needle{new string('a', 994)}";
        _files.AddFile(PathOf("a.txt"), line);

        JsonElement data = SearchData(("pattern", "needle.*"), ("regex", true));
        JsonElement match = Assert.Single(Matches(data));

        Assert.False(data.GetProperty("truncated").GetBoolean());
        Assert.Equal(line, match.GetProperty("text").GetString());
        Assert.Equal(1000, match.GetProperty("length").GetInt32());
        Assert.False(match.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "展示上限之后的匹配仍被搜索报告")]
    public void SearchTextReportsAMatchAfterTheDisplayLimit()
    {
        _files.AddFile(PathOf("a.txt"), $"{new string('a', 1000)}needle");

        JsonElement data = SearchData(("pattern", "needle"));
        JsonElement match = Assert.Single(Matches(data));

        Assert.Equal("needle", match.GetProperty("text").GetString());
        Assert.Equal(6, match.GetProperty("length").GetInt32());
        Assert.Equal(1000, match.GetProperty("offset").GetInt32());
        Assert.Equal(1006, match.GetProperty("endOffset").GetInt32());
        Assert.False(match.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "搜索保留匹配模式中的末尾空白")]
    public void SearchTextKeepsTrailingWhitespaceInTheMatch()
    {
        _files.AddFile(PathOf("a.txt"), "needle \n");

        JsonElement data = SearchData(("pattern", "needle "));
        JsonElement match = Assert.Single(Matches(data));

        Assert.Equal("needle ", match.GetProperty("text").GetString());
        Assert.Equal(7, match.GetProperty("length").GetInt32());
    }

    [Fact(DisplayName = "搜索跨行返回原文匹配内容")]
    public void SearchTextReturnsCrossLineMatchText()
    {
        _files.AddFile(PathOf("a.txt"), "before\r\nfoo\r\nbar\r\nafter");

        JsonElement data = SearchData(("pattern", "foo\r\nbar"));
        JsonElement match = Assert.Single(Matches(data));

        Assert.Equal("foo\r\nbar", match.GetProperty("text").GetString());
        Assert.Equal(8, match.GetProperty("length").GetInt32());
        Assert.Equal(2, match.GetProperty("line").GetInt32());
        Assert.Equal(0, match.GetProperty("offset").GetInt32());
        Assert.Equal(3, match.GetProperty("endLine").GetInt32());
        Assert.Equal(3, match.GetProperty("endOffset").GetInt32());
    }

    [Fact(DisplayName = "搜索默认不返回匹配内容与长度")]
    public void SearchTextOmitsMatchTextAndLengthByDefault()
    {
        _files.AddFile(PathOf("a.txt"), "needle");

        JsonElement data = CallData("SearchText", ("pattern", "needle"));
        JsonElement match = Assert.Single(Matches(data));

        Assert.False(match.TryGetProperty("text", out _));
        Assert.False(match.TryGetProperty("length", out _));
        Assert.False(match.TryGetProperty("truncated", out _));
        Assert.Equal(1, match.GetProperty("line").GetInt32());
        Assert.Equal(0, match.GetProperty("offset").GetInt32());
        Assert.Equal(6, match.GetProperty("endOffset").GetInt32());
    }

    [Fact(DisplayName = "唯一搜索返回唯一匹配")]
    public void SearchTextUniqueReturnsTheSingleOccurrence()
    {
        _files.AddFile(PathOf("a.txt"), "before\nneedle\nafter");

        JsonElement data = SearchData(("pattern", "needle"), ("unique", true));
        JsonElement match = Assert.Single(Matches(data));

        Assert.Equal(2, match.GetProperty("line").GetInt32());
        Assert.Equal("needle", match.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "唯一搜索接受单个正则匹配")]
    public void SearchTextUniqueAcceptsASingleRegexOccurrence()
    {
        _files.AddFile(PathOf("a.txt"), "before\nL22\nafter");

        JsonElement data = SearchData(
            ("pattern", @"L\d+"),
            ("regex", true),
            ("unique", true));
        JsonElement match = Assert.Single(Matches(data));

        Assert.Equal(2, match.GetProperty("line").GetInt32());
        Assert.Equal("L22", match.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "唯一搜索拒绝没有匹配")]
    public void SearchTextUniqueRejectsNoOccurrence()
    {
        _files.AddFile(PathOf("a.txt"), "needle");

        string output = Call("SearchText", ("pattern", "other"), ("unique", true));

        Assert.Equal("在 路径基准根 中 other 出现 0 次，不是唯一匹配。", output);
    }

    [Fact(DisplayName = "唯一搜索报告没有可搜索文件")]
    public void SearchTextUniqueReportsNoSearchableFile()
    {
        _files.AddDirectory(_root);

        string output = Call("SearchText", ("pattern", "needle"), ("unique", true));

        Assert.Equal("在 路径基准根 中没有可搜索的文件。", output);
    }

    [Fact(DisplayName = "唯一搜索拒绝跨多行")]
    public void SearchTextUniqueRejectsMultipleLines()
    {
        _files.AddFile(PathOf("a.txt"), "needle\nneedle");

        string output = Call("SearchText", ("pattern", "needle"), ("unique", true), ("includeText", true));

        Assert.Contains("至少出现 2 处", output);
        Assert.Contains("不是唯一匹配", output);
        Assert.Contains("1 |needle", output);
    }

    [Fact(DisplayName = "唯一搜索拒绝长行中的第二个匹配")]
    public void SearchTextUniqueRejectsASecondOccurrenceInALongLine()
    {
        _files.AddFile(
            PathOf("a.txt"),
            $"needle{new string('a', 9000)}\nneedle");

        string output = Call("SearchText", ("pattern", "needle"), ("unique", true));

        Assert.Contains("至少出现 2 处", output);
    }

    [Fact(DisplayName = "唯一搜索接受长行中的单个匹配")]
    public void SearchTextUniqueAcceptsASingleOccurrenceInALongLine()
    {
        _files.AddFile(PathOf("a.txt"), $"needle{new string('a', 9000)}");

        JsonElement data = SearchData(("pattern", "needle"), ("unique", true));
        JsonElement match = Assert.Single(Matches(data));

        Assert.Equal("needle", match.GetProperty("text").GetString());
        Assert.Equal(6, match.GetProperty("length").GetInt32());
        Assert.False(match.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "唯一搜索拒绝同一行的多个匹配")]
    public void SearchTextUniqueRejectsMultipleOccurrencesOnOneLine()
    {
        _files.AddFile(PathOf("a.txt"), "needle needle");

        string output = Call("SearchText", ("pattern", "needle"), ("unique", true), ("includeText", true));

        Assert.Contains("至少出现 2 处", output);
        Assert.Contains("1 |needle", output);
    }

    [Fact(DisplayName = "省略路径时列目录列出根")]
    public void ListDirectoryListsRootWhenPathOmitted()
    {
        _files.AddFile(PathOf("a.txt"), "x");
        _files.AddDirectory(PathOf("b"));

        JsonElement data = CallData("ListDirectory");

        Assert.Equal(".", data.GetProperty("path").GetString());
        Assert.Equal(["a.txt", "b"], EntryPaths(data));
        Assert.Equal(["file", "directory"], EntryKinds(data));
    }

    [Fact(DisplayName = "列目录列出子目录")]
    public void ListDirectoryListsSubdirectory()
    {
        _files.AddFile(PathOf("sub/a.txt"), "x");

        JsonElement data = CallData("ListDirectory", ("path", "sub"));

        Assert.Equal("sub", data.GetProperty("path").GetString());
        Assert.Equal([Path.Combine("sub", "a.txt")], EntryPaths(data));
    }

    [Fact(DisplayName = "列目录递归子目录输出根相对路径")]
    public void ListDirectoryRecursiveFromSubdirectoryUsesTheBasePath()
    {
        _files.AddFile(PathOf("sub/a.txt"), "x");
        _files.AddFile(PathOf("sub/nested/b.txt"), "x");

        JsonElement data = CallData("ListDirectory", ("path", "sub"), ("recursive", true));
        string?[] paths = EntryPaths(data);

        Assert.Equal("sub", data.GetProperty("path").GetString());
        Assert.Contains(Path.Combine("sub", "a.txt"), paths);
        Assert.Contains(Path.Combine("sub", "nested", "b.txt"), paths);
    }

    [Fact(DisplayName = "列目录拒绝缺失目录")]
    public void ListDirectoryRejectsMissingDirectory()
    {
        Assert.Contains("不存在", Call("ListDirectory", ("path", "nope")));
    }

    [Fact(DisplayName = "列目录拒绝文件路径")]
    public void ListDirectoryRejectsFilePath()
    {
        _files.AddFile(PathOf("a.txt"), "x");

        string output = Call("ListDirectory", ("path", "a.txt"));

        Assert.Contains("是文件", output);
        Assert.Contains("ReadFile", output);
    }

    [Fact(DisplayName = "列目录拒绝越出工作目录的路径")]
    public void ListDirectoryRejectsPathEscapingWorkingDirectory()
    {
        Assert.Contains("不在工作路径内", Call("ListDirectory", ("path", "..")));
    }

    [Fact(DisplayName = "列目录递归输出相对路径")]
    public void ListDirectoryRecursiveListsRelativePaths()
    {
        _files.AddFile(PathOf("a.txt"), "x");
        _files.AddFile(PathOf("sub/b.txt"), "x");
        _files.AddDirectory(PathOf("sub/nested"));

        JsonElement data = CallData("ListDirectory", ("recursive", true));
        string?[] paths = EntryPaths(data);

        Assert.Contains("a.txt", paths);
        Assert.Contains(Path.Combine("sub", "b.txt"), paths);
        Assert.Contains(Path.Combine("sub", "nested"), paths);
    }

    [Fact(DisplayName = "列目录深度一只列直接子项")]
    public void ListDirectoryDepthOneListsDirectChildren()
    {
        _files.AddFile(PathOf("a.txt"), "x");
        _files.AddFile(PathOf("sub/b.txt"), "x");

        JsonElement data = CallData("ListDirectory", ("depth", "1"));

        Assert.Equal(["a.txt", "sub"], EntryPaths(data));
    }

    [Fact(DisplayName = "列目录深度二包含下一层内容")]
    public void ListDirectoryDepthTwoIncludesTheNextLevel()
    {
        _files.AddFile(PathOf("sub/b.txt"), "x");
        _files.AddFile(PathOf("sub/nested/c.txt"), "x");

        JsonElement data = CallData("ListDirectory", ("depth", "2"));
        string?[] paths = EntryPaths(data);

        Assert.Contains(Path.Combine("sub", "b.txt"), paths);
        Assert.Contains(Path.Combine("sub", "nested"), paths);
        Assert.DoesNotContain(Path.Combine("sub", "nested", "c.txt"), paths);
    }

    [Fact(DisplayName = "列目录深度接受整数实参")]
    public void ListDirectoryDepthAcceptsANumericArgument()
    {
        _files.AddFile(PathOf("sub/b.txt"), "x");

        JsonElement data = CallData("ListDirectory", ("depth", 2));

        Assert.Contains(Path.Combine("sub", "b.txt"), EntryPaths(data));
    }

    [Fact(DisplayName = "列目录按类型过滤")]
    public void ListDirectoryFiltersByKind()
    {
        _files.AddFile(PathOf("a.txt"), "x");
        _files.AddDirectory(PathOf("sub"));

        JsonElement files = CallData("ListDirectory", ("kind", "file"));
        JsonElement directories = CallData("ListDirectory", ("kind", "directory"));

        Assert.Equal(["a.txt"], EntryPaths(files));
        Assert.Equal(["sub"], EntryPaths(directories));
    }

    [Fact(DisplayName = "列目录排除目录子树")]
    public void ListDirectoryExcludesADirectorySubtree()
    {
        _files.AddFile(PathOf("Tests/a.txt"), "x");
        _files.AddFile(PathOf("Source/b.txt"), "x");

        JsonElement data = CallData("ListDirectory", ("recursive", true), ("exclude", TestsDirectory));

        Assert.Equal(["Source", Path.Combine("Source", "b.txt")], EntryPaths(data));
    }

    [Fact(DisplayName = "列目录跳过禁止目录")]
    public void ListDirectorySkipsDeniedDirectories()
    {
        _files.AddFile(PathOf(".kuroe/catalog.json"), "x");
        _files.AddFile(PathOf("visible.txt"), "x");

        JsonElement data = CallData("ListDirectory", ("recursive", true));

        Assert.Equal(["visible.txt"], EntryPaths(data));
    }

    [Fact(DisplayName = "列目录名称包含区分大小写")]
    public void ListDirectoryNameIncludeIsCaseSensitive()
    {
        _files.AddFile(PathOf("A.TXT"), "x");
        _files.AddFile(PathOf("b.txt"), "x");

        JsonElement data = CallData("ListDirectory", ("include", TxtNames));

        Assert.Equal(["b.txt"], EntryPaths(data));
    }

    [Fact(DisplayName = "列目录拒绝未知类型")]
    public void ListDirectoryRejectsAnUnknownKind()
    {
        Assert.Contains("kind", Call("ListDirectory", ("kind", "other")));
    }

    [Fact(DisplayName = "列目录拒绝小于一的深度")]
    public void ListDirectoryRejectsADepthBelowOne()
    {
        Assert.Contains("参数 depth 要从 1 起", Call("ListDirectory", ("depth", "0")), StringComparison.Ordinal);
        Assert.Contains("参数 depth 要从 1 起", Call("ListDirectory", ("depth", "-1")), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "列目录截断超过上限的条目并报告总数")]
    public void ListDirectoryTruncatesEntriesBeyondTheLimitAndReportsTheTotal()
    {
        for (int index = 1; index <= DirectoryListingLimit.MaxEntries + 1; index++)
        {
            _files.AddFile(PathOf($"File{index:000}.cs"), "x");
        }

        JsonElement data = CallData("ListDirectory");

        Assert.Equal(DirectoryListingLimit.MaxEntries, data.GetProperty("entries").GetArrayLength());
        Assert.Equal(DirectoryListingLimit.MaxEntries + 1, data.GetProperty("totalEntries").GetInt32());
        Assert.True(data.GetProperty("truncated").GetBoolean());
        Assert.DoesNotContain(
            $"File{DirectoryListingLimit.MaxEntries + 1:000}.cs",
            data.GetProperty("entries").GetRawText(),
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "列目录在上限内不标记截断")]
    public void ListDirectoryReportsNoTruncationWithinTheLimit()
    {
        for (int index = 1; index <= DirectoryListingLimit.MaxEntries; index++)
        {
            _files.AddFile(PathOf($"File{index:000}.cs"), "x");
        }

        JsonElement data = CallData("ListDirectory");

        Assert.Equal(DirectoryListingLimit.MaxEntries, data.GetProperty("entries").GetArrayLength());
        Assert.Equal(DirectoryListingLimit.MaxEntries, data.GetProperty("totalEntries").GetInt32());
        Assert.False(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "写文件创建含内容的文件")]
    public void WriteFileCreatesFileWithContent()
    {
        JsonElement data = CallData("WriteFile", ("path", "notes.txt"), ("content", "记下要点\n第二行"));

        Assert.Equal("notes.txt", data.GetProperty("path").GetString());
        Assert.Equal(8, data.GetProperty("characters").GetInt32());
        Assert.False(data.GetProperty("append").GetBoolean());
        Assert.Equal("记下要点\n第二行", ReadText("notes.txt"));
    }

    [Fact(DisplayName = "写文件覆盖已有文件")]
    public void WriteFileOverwritesExistingFile()
    {
        _files.AddFile(PathOf("notes.txt"), "旧内容");

        JsonElement data = CallData("WriteFile", ("path", "notes.txt"), ("content", "新内容"));

        Assert.Equal("notes.txt", data.GetProperty("path").GetString());
        Assert.Equal(3, data.GetProperty("characters").GetInt32());
        Assert.Equal("新内容", ReadText("notes.txt"));
    }

    [Fact(DisplayName = "写文件创建缺失的父目录")]
    public void WriteFileCreatesMissingParentDirectories()
    {
        JsonElement data = CallData("WriteFile", ("path", "a/b/c.txt"), ("content", "x"));

        Assert.Equal(Path.Combine("a", "b", "c.txt"), data.GetProperty("path").GetString());
        Assert.Equal(1, data.GetProperty("characters").GetInt32());
        Assert.True(_files.FileExists(PathOf("a/b/c.txt")));
    }

    [Fact(DisplayName = "写文件以空内容创建空文件")]
    public void WriteFileCreatesEmptyFileWithEmptyContent()
    {
        JsonElement data = CallData("WriteFile", ("path", "empty.txt"), ("content", ""));

        Assert.Equal(0, data.GetProperty("characters").GetInt32());
        Assert.True(_files.FileExists(PathOf("empty.txt")));
        Assert.Empty(ReadText("empty.txt"));
    }

    [Fact(DisplayName = "追加写入保留已有内容")]
    public void WriteFileAppendKeepsExistingContent()
    {
        _files.AddFile(PathOf("notes.txt"), "旧");

        JsonElement data = CallData("WriteFile", ("path", "notes.txt"), ("content", "新"), ("append", true));

        Assert.Equal(1, data.GetProperty("characters").GetInt32());
        Assert.True(data.GetProperty("append").GetBoolean());
        Assert.Equal("旧新", ReadText("notes.txt"));
    }

    [Fact(DisplayName = "追加写入创建文件与父目录")]
    public void WriteFileAppendCreatesFileAndParents()
    {
        JsonElement data = CallData("WriteFile", ("path", "a/b.txt"), ("content", "x"), ("append", true));

        Assert.Equal(1, data.GetProperty("characters").GetInt32());
        Assert.True(data.GetProperty("append").GetBoolean());
        Assert.Equal("x", ReadText("a/b.txt"));
    }

    [Fact(DisplayName = "写文件拒绝缺少参数")]
    public void WriteFileRejectsMissingArguments()
    {
        Assert.Contains("缺少参数 path", Call("WriteFile", ("content", "x")));
        Assert.Contains("缺少参数 content", Call("WriteFile", ("path", "a.txt")));
    }

    [Fact(DisplayName = "写文件拒绝越出工作目录的路径")]
    public void WriteFileRejectsPathEscapingWorkingDirectory()
    {
        string output = Call("WriteFile", ("path", ".."), ("content", "x"));

        Assert.Contains("不在工作路径内", output);
    }

    [Fact(DisplayName = "写文件在目标是目录时拒绝")]
    public void WriteFileRejectsWhenTargetIsDirectory()
    {
        _files.AddDirectory(PathOf("dir"));

        string output = Call("WriteFile", ("path", "dir"), ("content", "x"));

        Assert.Contains("是目录", output);
    }

    [Fact(DisplayName = "写文件接受超过原上限的内容")]
    public void WriteFileWritesContentBeyondTheFormerLimit()
    {
        string content = new('a', 40001);

        JsonElement data = CallData("WriteFile", ("path", "big.txt"), ("content", content));

        Assert.Equal(content.Length, data.GetProperty("characters").GetInt32());
        Assert.Equal(content, ReadText("big.txt"));
    }

    [Fact(DisplayName = "设置编码时写文件写入带 BOM 的 UTF-16")]
    public void WriteFileWritesUtf16WithBomWhenEncodingSet()
    {
        JsonElement data = CallData(
            "WriteFile",
            ("path", "utf16.txt"),
            ("content", "内容"),
            ("encoding", "utf-16"));

        Assert.Equal(2, data.GetProperty("characters").GetInt32());
        byte[] written = ReadBytes("utf16.txt");
        Assert.Equal(0xFF, written[0]);
        Assert.Equal(0xFE, written[1]);
        Assert.Equal("内容", Encoding.Unicode.GetString(written, 2, written.Length - 2));
    }

    [Fact(DisplayName = "写文件拒绝未知编码")]
    public void WriteFileRejectsUnknownEncoding()
    {
        string output = Call("WriteFile", ("path", "bad.txt"), ("content", "x"), ("encoding", "gbk"));

        Assert.Contains("encoding 只支持", output);
        Assert.False(_files.FileExists(PathOf("bad.txt")));
    }

    [Fact(DisplayName = "文件信息报告大小与时间")]
    public void GetFileInfoReportsSizeAndTimes()
    {
        string target = PathOf("notes.txt");
        _files.AddFile(target, "x");
        DateTimeOffset at = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        _files.SetFacts(target, new FileFacts(42, at, at, at, FileAttributes.Archive));

        JsonElement data = CallData("GetFileInfo", ("path", "notes.txt"));
        JsonElement attributes = data.GetProperty("attributes");

        Assert.Equal("notes.txt", data.GetProperty("path").GetString());
        Assert.Equal(42, data.GetProperty("size").GetInt64());
        Assert.Equal("2026-01-02 03:04:05", data.GetProperty("created").GetString());
        Assert.Equal("2026-01-02 03:04:05", data.GetProperty("modified").GetString());
        Assert.Equal("2026-01-02 03:04:05", data.GetProperty("accessed").GetString());
        Assert.True(attributes.GetProperty("archive").GetBoolean());
    }

    [Fact(DisplayName = "文件信息报告只读属性")]
    public void GetFileInfoReportsReadOnlyAttribute()
    {
        string target = PathOf("notes.txt");
        _files.AddFile(target, "x");
        DateTimeOffset at = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        _files.SetFacts(target, new FileFacts(1, at, at, at, FileAttributes.ReadOnly));

        JsonElement data = CallData("GetFileInfo", ("path", "notes.txt"));
        JsonElement attributes = data.GetProperty("attributes");

        Assert.True(attributes.GetProperty("readOnly").GetBoolean());
        Assert.False(attributes.GetProperty("archive").GetBoolean());
    }

    [Fact(DisplayName = "文件信息拒绝缺少路径参数")]
    public void GetFileInfoRejectsMissingPathArgument()
    {
        Assert.Contains("缺少参数 path", Call("GetFileInfo"));
    }

    [Fact(DisplayName = "文件信息拒绝缺失文件")]
    public void GetFileInfoRejectsMissingFile()
    {
        Assert.Contains("不存在", Call("GetFileInfo", ("path", "nope.txt")));
    }

    [Fact(DisplayName = "文件信息拒绝目录")]
    public void GetFileInfoRejectsDirectory()
    {
        _files.AddDirectory(PathOf("dir"));

        string output = Call("GetFileInfo", ("path", "dir"));

        Assert.Contains("是目录", output);
        Assert.Contains("ListDirectory", output);
    }

    [Fact(DisplayName = "文件信息拒绝越出工作目录的路径")]
    public void GetFileInfoRejectsPathEscapingWorkingDirectory()
    {
        Assert.Contains("不在工作路径内", Call("GetFileInfo", ("path", "..")));
    }

    [Fact(DisplayName = "移动文件就地重命名")]
    public void MoveFileRenamesFileInPlace()
    {
        _files.AddFile(PathOf("old.txt"), "内容");

        JsonElement data = CallData("MoveFile", ("source", "old.txt"), ("target", "new.txt"));

        Assert.Equal("old.txt", data.GetProperty("source").GetString());
        Assert.Equal("new.txt", data.GetProperty("target").GetString());
        Assert.False(_files.FileExists(PathOf("old.txt")));
        Assert.Equal("内容", ReadText("new.txt"));
    }

    [Fact(DisplayName = "移动文件并创建缺失父目录")]
    public void MoveFileMovesFileAndCreatesMissingParentDirectory()
    {
        _files.AddFile(PathOf("a.txt"), "A内容");

        JsonElement data = CallData("MoveFile", ("source", "a.txt"), ("target", "nested/dir/b.txt"));

        Assert.Equal("a.txt", data.GetProperty("source").GetString());
        Assert.Equal(Path.Combine("nested", "dir", "b.txt"), data.GetProperty("target").GetString());
        Assert.Equal("A内容", ReadText("nested/dir/b.txt"));
    }

    [Fact(DisplayName = "移动目录连同其条目重命名")]
    public void MoveFileRenamesDirectoryWithItsEntries()
    {
        _files.AddFile(PathOf("old/a.txt"), "A内容");

        JsonElement data = CallData("MoveFile", ("source", "old"), ("target", "new"));

        Assert.Equal("old", data.GetProperty("source").GetString());
        Assert.Equal("new", data.GetProperty("target").GetString());
        Assert.False(_files.DirectoryExists(PathOf("old")));
        Assert.Equal("A内容", ReadText("new/a.txt"));
    }

    [Fact(DisplayName = "移动拒绝缺少参数")]
    public void MoveFileRejectsMissingArguments()
    {
        Assert.Contains("缺少参数 source", Call("MoveFile", ("target", "b.txt")));
        Assert.Contains("缺少参数 target", Call("MoveFile", ("source", "a.txt")));
    }

    [Fact(DisplayName = "移动拒绝缺失来源")]
    public void MoveFileRejectsMissingSource()
    {
        Assert.Contains("不存在", Call("MoveFile", ("source", "nope.txt"), ("target", "b.txt")));
        Assert.False(_files.FileExists(PathOf("b.txt")));
    }

    [Fact(DisplayName = "移动拒绝已存在的目标")]
    public void MoveFileRejectsExistingTarget()
    {
        _files.AddFile(PathOf("a.txt"), "A");
        _files.AddFile(PathOf("b.txt"), "B");

        string output = Call("MoveFile", ("source", "a.txt"), ("target", "b.txt"));

        Assert.Contains("已存在", output);
        Assert.Equal("B", ReadText("b.txt"));
        Assert.Equal("A", ReadText("a.txt"));
    }

    [Fact(DisplayName = "移动拒绝越出工作目录的路径")]
    public void MoveFileRejectsPathEscapingWorkingDirectory()
    {
        _files.AddFile(PathOf("a.txt"), "x");

        Assert.Contains("不在工作路径内", Call("MoveFile", ("source", ".."), ("target", "b.txt")));
        Assert.Contains("不在工作路径内", Call("MoveFile", ("source", "a.txt"), ("target", "../b.txt")));
        Assert.True(_files.FileExists(PathOf("a.txt")));
    }

    [Fact(DisplayName = "移动拒绝把目录移入自身")]
    public void MoveFileRejectsMovingDirectoryIntoItself()
    {
        _files.AddDirectory(PathOf("old"));

        string output = Call("MoveFile", ("source", "old"), ("target", "old/sub"));

        Assert.Contains("自身子目录", output);
        Assert.True(_files.DirectoryExists(PathOf("old")));
        Assert.False(_files.DirectoryExists(PathOf("old/sub")));
    }

    [Fact(DisplayName = "移动工具的说明提示重命名")]
    public void MoveFileDescriptionHintsRename()
    {
        ToolDefinition definition = Face()
            .Single(function => function.Definition.Path.Value == "file/write/MoveFile")
            .Definition;

        Assert.Contains("重命名", definition.Description);
    }

    [Fact(DisplayName = "删除工具删除文件")]
    public void DeleteFileDeletesFile()
    {
        _files.AddFile(PathOf("notes.txt"), "x");

        JsonElement data = CallData("DeleteFile", ("path", "notes.txt"));

        Assert.Equal("notes.txt", data.GetProperty("path").GetString());
        Assert.Equal("file", data.GetProperty("kind").GetString());
        Assert.False(_files.FileExists(PathOf("notes.txt")));
    }

    [Fact(DisplayName = "删除拒绝缺少路径参数")]
    public void DeleteFileRejectsMissingPathArgument()
    {
        Assert.Contains("缺少参数 path", Call("DeleteFile"));
    }

    [Fact(DisplayName = "删除拒绝缺失路径")]
    public void DeleteFileRejectsMissingPath()
    {
        string output = Call("DeleteFile", ("path", "nope.txt"));

        Assert.Contains("不存在", output);
    }

    [Fact(DisplayName = "删除空目录")]
    public void DeleteFileDeletesEmptyDirectory()
    {
        _files.AddDirectory(PathOf("empty"));

        JsonElement data = CallData("DeleteFile", ("path", "empty"));

        Assert.Equal("empty", data.GetProperty("path").GetString());
        Assert.Equal("directory", data.GetProperty("kind").GetString());
        Assert.False(_files.DirectoryExists(PathOf("empty")));
    }

    [Fact(DisplayName = "删除拒绝非空目录除非递归")]
    public void DeleteFileRejectsNonEmptyDirectoryWithoutRecursive()
    {
        _files.AddFile(PathOf("dir/a.txt"), "x");

        string output = Call("DeleteFile", ("path", "dir"));

        Assert.Contains("不为空", output);
        Assert.True(_files.FileExists(PathOf("dir/a.txt")));
    }

    [Fact(DisplayName = "递归时删除含内容的目录")]
    public void DeleteFileDeletesDirectoryWithContentsWhenRecursive()
    {
        _files.AddFile(PathOf("dir/a.txt"), "x");
        _files.AddFile(PathOf("dir/nested/b.txt"), "y");

        JsonElement data = CallData("DeleteFile", ("path", "dir"), ("recursive", true));

        Assert.Equal("dir", data.GetProperty("path").GetString());
        Assert.Equal("directory", data.GetProperty("kind").GetString());
        Assert.False(_files.DirectoryExists(PathOf("dir")));
    }

    [Fact(DisplayName = "删除拒绝越出工作目录的路径")]
    public void DeleteFileRejectsPathEscapingWorkingDirectory()
    {
        _files.AddFile(PathOf("a.txt"), "x");

        string output = Call("DeleteFile", ("path", ".."));

        Assert.Contains("不在工作路径内", output);
        Assert.True(_files.FileExists(PathOf("a.txt")));
    }

    [Fact(DisplayName = "删除拒绝路径基准本身")]
    public void DeleteFileRejectsThePathBaseItself()
    {
        _files.AddFile(PathOf("a.txt"), "x");

        string output = Call("DeleteFile", ("path", "."), ("recursive", true));

        Assert.Contains("路径基准目录本身", output);
        Assert.True(_files.FileExists(PathOf("a.txt")));
    }

    [Fact(DisplayName = "删除拒绝带末尾分隔符的路径基准")]
    public void DeleteFileRejectsThePathBaseWithATrailingSeparator()
    {
        _files.AddFile(PathOf("a.txt"), "x");

        string output = Call("DeleteFile", ("path", $".{Path.DirectorySeparatorChar}"), ("recursive", true));

        Assert.Contains("路径基准目录本身", output);
        Assert.True(_files.FileExists(PathOf("a.txt")));
    }

    [Fact(DisplayName = "根绑定带末尾分隔符时删除拒绝路径基准")]
    public void DeleteFileRejectsThePathBaseWhenTheRootBindingHasATrailingSeparator()
    {
        _files.AddFile(PathOf("a.txt"), "x");

        DeleteFileTool tool = new(_root + Path.DirectorySeparatorChar, _files);
        string output = ToolResult.Render(tool.Function.Invoke(
            new ToolCallArguments(new Dictionary<string, object?> { ["path"] = ".", ["recursive"] = true })));

        Assert.Contains("路径基准目录本身", output);
        Assert.True(_files.FileExists(PathOf("a.txt")));
    }

    [Fact(DisplayName = "删除拒绝禁止目录")]
    public void DeleteFileRejectsTheDeniedDirectories()
    {
        _files.AddFile(PathOf(".kuroe/catalog.json"), "密钥");
        _files.AddFile(PathOf(".git/config"), "仓库配置");

        Assert.Contains("黑名单", Call("DeleteFile", ("path", ".kuroe/catalog.json")));
        Assert.Contains("黑名单", Call("DeleteFile", ("path", ".git"), ("recursive", true)));
        Assert.True(_files.FileExists(PathOf(".kuroe/catalog.json")));
        Assert.True(_files.FileExists(PathOf(".git/config")));
    }

    [Fact(DisplayName = "替换跨文件替换并报告行")]
    public void ReplaceTextReplacesAcrossFilesAndReportsLines()
    {
        _files.AddFile(PathOf("a.txt"), "needle\nneedle");
        _files.AddFile(PathOf("sub/b.txt"), "needle");
        string[] paths = ["."];
        string[] include = ["*.txt"];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", "x"),
            ("include", include));
        JsonElement[] files = Files(data);

        Assert.Equal(2, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal(3, data.GetProperty("totalReplacements").GetInt32());
        Assert.Equal(["a.txt", Path.Combine("sub", "b.txt")], FilePaths(data));
        Assert.Equal([2, 1], files.Select(file => file.GetProperty("replacements").GetInt32()));
        Assert.Equal([1, 2], files[0].GetProperty("lines").EnumerateArray().Select(line => line.GetInt32()));
        Assert.Equal([1], files[1].GetProperty("lines").EnumerateArray().Select(line => line.GetInt32()));
        Assert.Equal("x\nx", ReadText("a.txt"));
        Assert.Equal("x", ReadText("sub/b.txt"));
    }

    [Fact(DisplayName = "替换逐文件结果按上限截断")]
    public void ReplaceTextTruncatesTheFileListAtTheLimit()
    {
        for (int index = 1; index <= ReplaceTextLimit.MaxFiles + 1; index++)
        {
            _files.AddFile(PathOf($"File{index:000}.txt"), "needle");
        }

        string[] paths = ["."];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", "x"));

        Assert.Equal(ReplaceTextLimit.MaxFiles, data.GetProperty("files").GetArrayLength());
        Assert.Equal(ReplaceTextLimit.MaxFiles + 1, data.GetProperty("totalFiles").GetInt32());
        Assert.Equal(ReplaceTextLimit.MaxFiles + 1, data.GetProperty("changedFiles").GetInt32());
        Assert.True(data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "替换逐文件行号按上限截断")]
    public void ReplaceTextTruncatesTheLineListAtTheLimit()
    {
        int lines = ReplaceTextLimit.MaxLinesPerFile + 1;
        _files.AddFile(
            PathOf("many.txt"),
            string.Join('\n', Enumerable.Repeat("needle", lines)));
        string[] paths = ["."];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", "x"));

        JsonElement file = Assert.Single(Files(data));
        Assert.Equal(ReplaceTextLimit.MaxLinesPerFile, file.GetProperty("lines").GetArrayLength());
        Assert.Equal(lines, file.GetProperty("totalLines").GetInt32());
        Assert.True(file.GetProperty("linesTruncated").GetBoolean());
    }

    [Fact(DisplayName = "文件工具替换试运行不写入")]
    public void ReplaceTextDryRunDoesNotWrite()
    {
        string file = PathOf("a.txt");
        _files.AddFile(file, "needle");
        string[] paths = ["."];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", "x"),
            ("dryRun", true));

        Assert.True(data.GetProperty("dryRun").GetBoolean());
        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal(1, data.GetProperty("totalReplacements").GetInt32());
        Assert.Equal("needle", ReadText("a.txt"));
    }

    [Fact(DisplayName = "替换接受路径列表")]
    public void ReplaceTextAcceptsAPathList()
    {
        _files.AddFile(PathOf("Source/a.txt"), "needle");
        _files.AddFile(PathOf("b.txt"), "needle");

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", stringArray1),
            ("pattern", "needle"),
            ("replacement", "x"));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal([Path.Combine("Source", "a.txt")], FilePaths(data));
        Assert.Equal("x", ReadText("Source/a.txt"));
        Assert.Equal("needle", ReadText("b.txt"));
    }

    [Fact(DisplayName = "同一行多个匹配时替换只报告一行")]
    public void ReplaceTextReportsOneLineForMultipleMatchesOnTheSameLine()
    {
        _files.AddFile(PathOf("a.txt"), "needle needle");
        string[] paths = ["."];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", "x"));
        JsonElement file = Assert.Single(Files(data));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal(2, data.GetProperty("totalReplacements").GetInt32());
        Assert.Equal(2, file.GetProperty("replacements").GetInt32());
        Assert.Equal([1], file.GetProperty("lines").EnumerateArray().Select(line => line.GetInt32()));
    }

    [Fact(DisplayName = "设置编码时替换写入带 BOM 的 UTF-16")]
    public void ReplaceTextWritesUtf16WithBomWhenEncodingSet()
    {
        string file = PathOf("a.txt");
        _files.AddFile(file, "needle");
        string[] paths = ["."];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", "替换"),
            ("encoding", "utf-16"));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        byte[] bytes = ReadBytes("a.txt");
        Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes[..2]);
        Assert.Equal("替换", Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Fact(DisplayName = "替换拒绝缺少路径")]
    public void ReplaceTextRejectsMissingPaths()
    {
        string output = Call("ReplaceText", ("pattern", "x"), ("replacement", "y"));

        Assert.Contains("缺少参数 paths", output);
    }

    [Fact(DisplayName = "替换拒绝空模式与未知编码")]
    public void ReplaceTextRejectsEmptyPatternAndUnknownEncoding()
    {
        string[] paths = ["."];

        Assert.Contains("pattern", Call("ReplaceText", ("paths", paths), ("pattern", ""), ("replacement", "y")));
        Assert.Contains(
            "encoding 只支持",
            Call("ReplaceText", ("paths", paths), ("pattern", "x"), ("replacement", "y"), ("encoding", "gbk")));
    }

    [Fact(DisplayName = "替换接受空白模式")]
    public void ReplaceTextAcceptsAWhitespacePattern()
    {
        _files.AddFile(PathOf("a.txt"), "a b");
        string[] paths = ["a.txt"];

        JsonElement data = CallData("ReplaceText", ("paths", paths), ("pattern", " "), ("replacement", "_"));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal(1, data.GetProperty("totalReplacements").GetInt32());
        Assert.Equal("a_b", ReadText("a.txt"));
    }

    [Fact(DisplayName = "替换接受超过原上限的模式")]
    public void ReplaceTextAcceptsPatternBeyondTheFormerLimit()
    {
        string pattern = new('a', 40001);
        _files.AddFile(PathOf("a.txt"), $"x{pattern}y");
        string[] paths = ["a.txt"];

        JsonElement data = CallData("ReplaceText", ("paths", paths), ("pattern", pattern), ("replacement", "z"));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal("xzy", ReadText("a.txt"));
    }

    [Fact(DisplayName = "替换接受超过原上限的替换文本")]
    public void ReplaceTextAcceptsReplacementBeyondTheFormerLimit()
    {
        _files.AddFile(PathOf("a.txt"), "needle");
        string replacement = new('b', 40001);
        string[] paths = ["a.txt"];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", replacement));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal(replacement, ReadText("a.txt"));
    }

    [Fact(DisplayName = "替换报告没有匹配")]
    public void ReplaceTextReportsNoMatch()
    {
        _files.AddFile(PathOf("a.txt"), "other");
        string[] paths = ["."];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", "x"));

        Assert.Equal(0, data.GetProperty("files").GetArrayLength());
        Assert.Equal(0, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal(0, data.GetProperty("totalReplacements").GetInt32());
        Assert.Equal("other", ReadText("a.txt"));
    }

    [Fact(DisplayName = "替换拒绝禁止目录")]
    public void ReplaceTextRejectsTheDeniedDirectories()
    {
        _files.AddFile(PathOf(".kuroe/catalog.json"), "needle");
        string[] paths = [".kuroe/catalog.json"];

        string output = Call("ReplaceText", ("paths", paths), ("pattern", "needle"), ("replacement", "x"));

        Assert.Contains("黑名单", output);
    }

    [Fact(DisplayName = "替换排除名称命中的目录子树")]
    public void ReplaceTextExcludesADirectorySubtree()
    {
        _files.AddFile(PathOf("Tests/a.txt"), "needle");
        _files.AddFile(PathOf("Source/b.txt"), "needle");
        string[] paths = ["."];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "needle"),
            ("replacement", "x"),
            ("exclude", TestsDirectory));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal([Path.Combine("Source", "b.txt")], FilePaths(data));
        Assert.Equal("needle", ReadText("Tests/a.txt"));
        Assert.Equal("x", ReadText("Source/b.txt"));
    }

    [Fact(DisplayName = "文件工具替换展开正则分组引用")]
    public void ReplaceTextExpandsRegexGroupReferences()
    {
        _files.AddFile(PathOf("a.txt"), "abc123");
        string[] paths = ["a.txt"];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "([a-z]+)(\\d+)"),
            ("replacement", "$2-$1"),
            ("regex", true));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal("123-abc", ReadText("a.txt"));
    }

    [Fact(DisplayName = "替换保留未知分组引用为字面量")]
    public void ReplaceTextKeepsUnknownGroupReferencesLiteral()
    {
        _files.AddFile(PathOf("a.txt"), "abc");
        string[] paths = ["a.txt"];

        JsonElement data = CallData(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "(?<word>[a-z]+)"),
            ("replacement", "${nope}"),
            ("regex", true));

        Assert.Equal(1, data.GetProperty("changedFiles").GetInt32());
        Assert.Equal("${nope}", ReadText("a.txt"));
    }

    [Fact(DisplayName = "替换拒绝非法正则且不写入")]
    public void ReplaceTextRejectsAnInvalidRegexWithoutWriting()
    {
        _files.AddFile(PathOf("a.txt"), "text");
        string[] paths = ["a.txt"];

        string output = Call(
            "ReplaceText",
            ("paths", paths),
            ("pattern", "("),
            ("replacement", "x"),
            ("regex", true));

        Assert.Contains("pattern", output);
        Assert.Equal("text", ReadText("a.txt"));
    }

    [Fact(DisplayName = "替换把路径声明为必填路径列表")]
    public void ReplaceTextDeclaresPathsAsARequiredPathList()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        JsonElement paths = Parameter(definitions, "ReplaceText", "paths");

        Assert.True(Required(definitions, "ReplaceText", "paths"));
        Assert.True(IsTextList(paths));
    }

    [Fact(DisplayName = "工具面函数拆分为读取与写入两组")]
    public void FaceFunctionsSplitIntoReadAndWriteGroups()
    {
        Dictionary<string, string> paths = Face()
            .ToDictionary(function => function.Definition.Path.Name.Value, function => function.Definition.Path.Value);

        string[] readFunctions = ["ReadFile", "SearchText", "ListDirectory", "GetFileInfo"];
        string[] writeFunctions = ["WriteFile", "ReplaceText", "MoveFile", "DeleteFile"];
        foreach (string name in readFunctions)
        {
            Assert.Equal($"file/read/{name}", paths[name]);
        }

        foreach (string name in writeFunctions)
        {
            Assert.Equal($"file/write/{name}", paths[name]);
        }
    }


    [Fact(DisplayName = "读取声明可选读取上限")]
    public void ReadFileDeclaresOptionalReadLimits()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        JsonElement limit = Parameter(definitions, "ReadFile", "maxChars");

        Assert.False(Required(definitions, "ReadFile", "maxChars"));
        Assert.False(IsFlag(limit));
    }

    [Fact(DisplayName = "读取与列目录把数值参数声明为整数")]
    public void NumericParametersAreDeclaredAsIntegers()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        foreach ((string function, string name) in new[]
        {
            ("ReadFile", "from"),
            ("ReadFile", "to"),
            ("ReadFile", "tail"),
            ("ReadFile", "maxChars"),
            ("ListDirectory", "depth"),
        })
        {
            Assert.False(Required(definitions, function, name));
            Assert.Equal("integer", Parameter(definitions, function, name).GetProperty("type").GetString());
        }
    }

    [Fact(DisplayName = "搜索把唯一匹配声明为可选开关")]
    public void SearchTextDeclaresUniqueAsAnOptionalSwitch()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        JsonElement unique = Parameter(definitions, "SearchText", "unique");

        Assert.True(IsFlag(unique));
        Assert.False(Required(definitions, "SearchText", "unique"));
    }

    [Fact(DisplayName = "搜索声明名称筛选与每文件首个匹配")]
    public void SearchTextDeclaresNameFiltersAndFirstPerFile()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        foreach (string name in new[] { "include", "exclude" })
        {
            JsonElement filter = Parameter(definitions, "SearchText", name);

            Assert.True(IsTextList(filter));
            Assert.False(Required(definitions, "SearchText", name));
        }

        JsonElement firstPerFile = Parameter(definitions, "SearchText", "firstPerFile");
        Assert.True(IsFlag(firstPerFile));
        Assert.False(Required(definitions, "SearchText", "firstPerFile"));

        JsonElement includeText = Parameter(definitions, "SearchText", "includeText");
        Assert.True(IsFlag(includeText));
        Assert.False(Required(definitions, "SearchText", "includeText"));
        Assert.False(includeText.GetProperty("default").GetBoolean());
    }

    [Fact(DisplayName = "替换声明名称筛选")]
    public void ReplaceTextDeclaresNameFilters()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        foreach (string name in new[] { "include", "exclude" })
        {
            JsonElement filter = Parameter(definitions, "ReplaceText", name);

            Assert.True(IsTextList(filter));
            Assert.False(Required(definitions, "ReplaceText", name));
        }
    }

    [Fact(DisplayName = "列目录声明递归深度类型与名称筛选")]
    public void ListDirectoryDeclaresRecursiveDepthKindAndFilters()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        Assert.True(IsFlag(Parameter(definitions, "ListDirectory", "recursive")));
        Assert.False(IsFlag(Parameter(definitions, "ListDirectory", "depth")));
        Assert.False(IsFlag(Parameter(definitions, "ListDirectory", "kind")));
        Assert.True(IsTextList(Parameter(definitions, "ListDirectory", "include")));
        Assert.True(IsTextList(Parameter(definitions, "ListDirectory", "exclude")));
    }

    [Fact(DisplayName = "读取声明尾部")]
    public void ReadFileDeclaresTail()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        Assert.False(IsFlag(Parameter(definitions, "ReadFile", "tail")));
        Assert.False(Required(definitions, "ReadFile", "tail"));
    }

    [Fact(DisplayName = "写文件声明追加开关")]
    public void WriteFileDeclaresAppendAsAnOptionalSwitch()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        JsonElement append = Parameter(definitions, "WriteFile", "append");

        Assert.True(IsFlag(append));
        Assert.False(Required(definitions, "WriteFile", "append"));
    }

    [Fact(DisplayName = "文件工具不再声明后缀参数")]
    public void FaceDoesNotDeclareAnExtensionsParameter()
    {
        Assert.DoesNotContain(
            Face().SelectMany(function => PropertyNames(function.Definition)),
            name => name == "extensions");
    }

    [Fact(DisplayName = "搜索与替换把正则声明为可选开关")]
    public void SearchTextAndReplaceTextDeclareRegexAsAnOptionalSwitch()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        foreach (string name in new[] { "SearchText", "ReplaceText" })
        {
            JsonElement regex = Parameter(definitions, name, "regex");

            Assert.True(IsFlag(regex));
            Assert.False(Required(definitions, name, "regex"));
        }
    }

    [Fact(DisplayName = "删除把递归声明为可选开关")]
    public void DeleteFileDeclaresRecursiveAsAnOptionalSwitch()
    {
        IReadOnlyList<ToolDefinition> definitions =
            [.. Face().Select(function => function.Definition)];

        JsonElement recursive = Parameter(definitions, "DeleteFile", "recursive");

        Assert.True(IsFlag(recursive));
        Assert.False(Required(definitions, "DeleteFile", "recursive"));
    }

    [Fact(DisplayName = "读取拒绝 Kuroe 与 Git 目录")]
    public void ReadFileRejectsKuroeAndGitDirectories()
    {
        _files.AddFile(PathOf(".kuroe/catalog.json"), "密钥");
        _files.AddFile(PathOf(".git/config"), "仓库配置");

        Assert.Contains("黑名单", Call("ReadFile", ("path", ".kuroe/catalog.json")));
        Assert.Contains("黑名单", Call("ReadFile", ("path", ".git/config")));
    }

    [Fact(DisplayName = "列目录与文件信息拒绝禁止目录")]
    public void ListDirectoryAndGetFileInfoRejectTheDeniedDirectories()
    {
        _files.AddFile(PathOf(".kuroe/catalog.json"), "密钥");

        Assert.Contains("黑名单", Call("ListDirectory", ("path", ".kuroe")));
        Assert.Contains("黑名单", Call("GetFileInfo", ("path", ".kuroe/catalog.json")));
    }

    [Fact(DisplayName = "写入与移动拒绝禁止目录")]
    public void WriteAndMoveRejectTheDeniedDirectories()
    {
        _files.AddFile(PathOf("a.txt"), "一\n二\n三");

        Assert.Contains("黑名单", Call("WriteFile", ("path", ".git/config"), ("content", "x")));
        Assert.Contains("黑名单", Call("MoveFile", ("source", "a.txt"), ("target", ".kuroe/a.txt")));
        Assert.Contains("黑名单", Call("MoveFile", ("source", ".git/config"), ("target", "b.txt")));
    }

    [Fact(DisplayName = "显式上下文读取映射的根端口")]
    public void ExplicitContextReadsTheMappedRootPort()
    {
        _files.AddFile(PathOf("mapped.txt"), "映射内容");

        ExecutionPortName port = new("工作区");
        ToolContext context = new(
            new FixedPortAccess(port, _root),
            new Dictionary<string, IReadOnlyDictionary<string, ExecutionPortName>>
            {
                ["file/read/ReadFile"] = new Dictionary<string, ExecutionPortName>
                {
                    [PathVariables.RootName] = port,
                },
            },
            new UnusedEntry(),
            1,
            1,
            [new ToolPath("file/read/ReadFile")]);

        ErrorOr<ToolPayload> result = new ReadFileTool(context.For("file/read/ReadFile"), _root, _files)
            .Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["path"] = "mapped.txt" }));

        JsonElement data = result.Value.Data;

        Assert.Equal("mapped.txt", data.GetProperty("path").GetString());
        Assert.Equal(1, data.GetProperty("from").GetInt32());
        Assert.Equal(1, data.GetProperty("to").GetInt32());
        Assert.Equal("映射内容", data.GetProperty("text").GetString());
    }

    [Fact(DisplayName = "没有映射的上下文拒绝工具调用")]
    public void ContextWithoutAMappingRejectsTheToolCall()
    {
        ToolContext context = new(
            new FixedPortAccess(new ExecutionPortName("工作区"), _root),
            new Dictionary<string, IReadOnlyDictionary<string, ExecutionPortName>>(),
            new UnusedEntry(),
            1,
            1,
            []);

        string output = ToolResult.Render(new ReadFileTool(context.For("file/read/ReadFile"), _root, _files)
            .Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["path"] = "a.txt" })));

        Assert.Contains("路径变量 root 未连接或为空", output);
    }

    [Fact(DisplayName = "文件工具返回基准路径与相对路径")]
    public void FileToolsReportTheBasePathAndRelativePaths()
    {
        _files.AddFile(PathOf("sub/a.txt"), "needle");

        JsonElement read = CallData("ReadFile", ("path", PathOf("sub/a.txt")));
        JsonElement normalized = CallData("ReadFile", ("path", Path.Combine("sub", "..", "sub", "a.txt")));
        JsonElement list = CallData("ListDirectory", ("path", "sub"));
        JsonElement info = CallData("GetFileInfo", ("path", PathOf("sub/a.txt")));
        JsonElement search = SearchData(("pattern", "needle"));
        JsonElement replace = CallData(
            "ReplaceText",
            ("paths", Subdirectory),
            ("pattern", "needle"),
            ("replacement", "x"));
        JsonElement write = CallData("WriteFile", ("path", PathOf("sub/new.txt")), ("content", "x"));
        JsonElement move = CallData(
            "MoveFile",
            ("source", PathOf("sub/new.txt")),
            ("target", PathOf("sub/moved.txt")));
        JsonElement delete = CallData("DeleteFile", ("path", PathOf("sub/moved.txt")));

        string basePath = Path.GetFullPath(_root);
        string file = Path.Combine("sub", "a.txt");

        foreach (JsonElement data in new[] { read, normalized, list, info, search, replace, write, move, delete })
        {
            Assert.Equal(basePath, data.GetProperty("basePath").GetString());
        }

        Assert.Equal(file, read.GetProperty("path").GetString());
        Assert.Equal(file, normalized.GetProperty("path").GetString());
        Assert.Equal("sub", list.GetProperty("path").GetString());
        Assert.Equal([file], EntryPaths(list));
        Assert.Equal(file, info.GetProperty("path").GetString());
        Assert.Equal([file], MatchPaths(search));
        Assert.Equal([file], FilePaths(replace));
        Assert.Equal(Path.Combine("sub", "new.txt"), write.GetProperty("path").GetString());
        Assert.Equal(Path.Combine("sub", "new.txt"), move.GetProperty("source").GetString());
        Assert.Equal(Path.Combine("sub", "moved.txt"), move.GetProperty("target").GetString());
        Assert.Equal(Path.Combine("sub", "moved.txt"), delete.GetProperty("path").GetString());
    }

    private string PathOf(string relative) => Path.GetFullPath(Path.Combine(_root, relative));

    private string ReadText(string relative) => _files.ReadText(PathOf(relative));

    private byte[] ReadBytes(string relative) => _files.ReadBytes(PathOf(relative));

    /// <summary>文件工具面的全部函数，按函数名取用。</summary>
    private IReadOnlyList<ToolFunction> Face() =>
    [
        new ReadFileTool(_root, _files).Function,
        new SearchTextTool(_root, _files).Function,
        new ListDirectoryTool(_root, _files).Function,
        new WriteFileTool(_root, _files).Function,
        new ReplaceTextTool(_root, _files).Function,
        new MoveFileTool(_root, _files).Function,
        new DeleteFileTool(_root, _files).Function,
        new GetFileInfoTool(_root, _files).Function,
    ];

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

    private JsonElement SearchData(params (string Key, object? Value)[] args)
    {
        (string Key, object? Value)[] parameters = [.. args, ("includeText", true)];

        return CallData("SearchText", parameters);
    }



    private static JsonElement[] Matches(JsonElement data) =>
        [.. data.GetProperty("matches").EnumerateArray()];

    private static string?[] MatchPaths(JsonElement data) =>
        [.. Matches(data).Select(match => match.GetProperty("path").GetString())];

    private static int[] MatchLines(JsonElement data) =>
        [.. Matches(data).Select(match => match.GetProperty("line").GetInt32())];

    private static string?[] MatchTexts(JsonElement data) =>
        [.. Matches(data).Select(match => match.GetProperty("text").GetString())];

    private static JsonElement[] Files(JsonElement data) =>
        [.. data.GetProperty("files").EnumerateArray()];

    private static string?[] FilePaths(JsonElement data) =>
        [.. Files(data).Select(file => file.GetProperty("path").GetString())];

    private static string?[] EntryPaths(JsonElement data) =>
        [.. data.GetProperty("entries").EnumerateArray()
            .Select(entry => entry.GetProperty("path").GetString())];

    private static string?[] EntryKinds(JsonElement data) =>
        [.. data.GetProperty("entries").EnumerateArray()
            .Select(entry => entry.GetProperty("type").GetString())];

    private string Render(string name, params (string Key, object? Value)[] args) =>
        ToolResult.Render(Face()
            .Single(function => function.Definition.Path.Name.Value == name)
            .Invoke(new ToolCallArguments(args.ToDictionary(pair => pair.Key, pair => pair.Value))));

    /// <summary>按函数名与参数名取参数 schema。</summary>
    private static JsonElement Parameter(IReadOnlyList<ToolDefinition> definitions, string function, string name) =>
        definitions.Single(definition => definition.Path.Name.Value == function)
            .InputSchema.Json.GetProperty("properties").GetProperty(name);

    /// <summary>按函数名与参数名判断是否为必填参数。</summary>
    private static bool Required(IReadOnlyList<ToolDefinition> definitions, string function, string name) =>
        definitions.Single(definition => definition.Path.Name.Value == function)
            .InputSchema.Json.TryGetProperty("required", out JsonElement required)
        && required.EnumerateArray().Any(item => item.GetString() == name);

    /// <summary>参数是布尔开关。</summary>
    private static bool IsFlag(JsonElement parameter) =>
        parameter.GetProperty("type").GetString() == "boolean";

    /// <summary>参数是文本列表。</summary>
    private static bool IsTextList(JsonElement parameter) =>
        parameter.GetProperty("type").GetString() == "array";

    /// <summary>函数的输入 schema 属性名。</summary>
    private static IReadOnlyList<string> PropertyNames(ToolDefinition definition) =>
        [.. definition.InputSchema.Json.GetProperty("properties").EnumerateObject().Select(property => property.Name)];

    /// <summary>固定返回一个端口文本的访问。</summary>
    private sealed class FixedPortAccess(ExecutionPortName fixedPort, string text) : IExecutionPortAccess
    {
        public IReadOnlyList<ExecutionOutputPort> Outputs => [];

        public string? Text(ExecutionPortName port) => port == fixedPort ? text : null;
    }

    private sealed class UnusedEntry : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => throw new NotSupportedException();

        public ExecutionStatus ReadStatus() => throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            throw new NotSupportedException();

        public void AppendEntry(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendContent(string format, string label, string delta)
        {
        }

        public void ReportProgress(string text)
        {
        }
    }
}
