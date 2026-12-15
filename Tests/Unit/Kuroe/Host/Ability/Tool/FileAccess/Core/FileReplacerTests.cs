using System.Text;
using ErrorOr;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Tests;

/// <summary>批量文本替换：范围展开、名称过滤、二进制跳过、预览、编码与原文换行保持。</summary>
public sealed class FileReplacerTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
    private readonly InMemoryWorkspaceFiles _files = new();

    [Fact(DisplayName = "替换改变每个匹配的文件")]
    public void ReplaceChangesEveryMatchingFile()
    {
        string first = Path.Combine(_root, "a.txt");
        string second = Path.Combine(_root, "sub", "b.txt");
        _files.AddFile(first, "needle\nneedle");
        _files.AddFile(second, "needle");

        TextReplaceResult result = Run(["."], Replacement("needle", "x"), include: ["*.txt"]);

        Assert.Equal(2, result.ChangedFiles);
        Assert.Equal(3, result.Replacements);
        Assert.Equal("x\nx", _files.ReadText(first));
        Assert.Equal("x", _files.ReadText(second));
        Assert.Equal([1, 2], result.Files.Single(file => Path.GetFileName(file.File.Value) == "a.txt").Lines);
    }

    [Fact(DisplayName = "替换按原文换行匹配")]
    public void ReplaceMatchesRawNewlinesInPatterns()
    {
        string file = Path.Combine(_root, "a.txt");
        _files.AddFile(file, "one\r\ntwo");

        TextReplaceResult result = Run(["."], Replacement("one\ntwo", "x"));

        Assert.Empty(result.Files);
        Assert.Equal("one\r\ntwo", _files.ReadText(file));
    }

    [Fact(DisplayName = "替换按名称过滤")]
    public void ReplaceFiltersByName()
    {
        string code = Path.Combine(_root, "a.cs");
        string text = Path.Combine(_root, "a.md");
        _files.AddFile(code, "needle");
        _files.AddFile(text, "needle");

        TextReplaceResult result = Run(["."], Replacement("needle", "x"), include: ["*.cs"]);

        Assert.Equal(1, result.ChangedFiles);
        Assert.Equal("x", _files.ReadText(code));
        Assert.Equal("needle", _files.ReadText(text));
    }

    [Fact(DisplayName = "替换跳过二进制文件")]
    public void ReplaceSkipsBinaryFiles()
    {
        string text = Path.Combine(_root, "a.txt");
        string binary = Path.Combine(_root, "b.bin");
        _files.AddFile(text, "needle");
        _files.AddBytes(binary, [0x00, 0x6E, 0x65, 0x65, 0x64, 0x6C, 0x65]);

        TextReplaceResult result = Run(["."], Replacement("needle", "x"));

        Assert.Equal(1, result.ChangedFiles);
        Assert.Equal("x", _files.ReadText(text));
    }

    [Fact(DisplayName = "文件替换试运行不写入")]
    public void ReplaceDryRunDoesNotWrite()
    {
        string file = Path.Combine(_root, "a.txt");
        _files.AddFile(file, "needle");

        TextReplaceResult result = Run(["."], Replacement("needle", "x"), dryRun: true);

        Assert.Equal(1, result.ChangedFiles);
        Assert.Equal("needle", _files.ReadText(file));
    }

    [Fact(DisplayName = "替换报告没有匹配且不触碰文件")]
    public void ReplaceReportsNoMatchWithoutTouchingFiles()
    {
        string file = Path.Combine(_root, "a.txt");
        _files.AddFile(file, "other");

        TextReplaceResult result = Run(["."], Replacement("needle", "x"));

        Assert.Empty(result.Files);
        Assert.Equal(1, result.ScannedFiles);
        Assert.Equal("other", _files.ReadText(file));
    }

    [Fact(DisplayName = "替换拒绝越出工作目录的路径")]
    public void ReplaceRejectsPathEscapingWorkingDirectory()
    {
        ErrorOr<TextReplaceResult> result = new FileReplacer(Scope())
            .Replace(Selection([".."]), Replacement("needle", "x"), dryRun: false, encodingOverride: null);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Path, result.FirstError.Code);
        Assert.Contains("不在工作目录内", result.FirstError.Description);
    }

    [Fact(DisplayName = "替换跳过禁止目录")]
    public void ReplaceSkipsDeniedDirectories()
    {
        string file = Path.Combine(_root, ".kuroe", "catalog.json");
        _files.AddFile(file, "needle");

        TextReplaceResult result = Run(["."], Replacement("needle", "x"), access: DenyAccess());

        Assert.Empty(result.Files);
        Assert.Equal("needle", _files.ReadText(file));
    }

    [Fact(DisplayName = "替换保留编码与 replacement 原文换行")]
    public void ReplacePreservesEncodingAndRawReplacementNewlines()
    {
        string file = Path.Combine(_root, "utf16.txt");
        _files.AddFile(file, "a\r\nb", Encoding.Unicode);

        TextReplaceResult result = Run(["."], Replacement("a", "x\ny"));

        byte[] bytes = _files.ReadBytes(file);
        Assert.Equal(1, result.ChangedFiles);
        Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes[..2]);
        Assert.Equal("x\ny\r\nb", Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Fact(DisplayName = "替换遵循编码覆盖")]
    public void ReplaceHonorsEncodingOverride()
    {
        string file = Path.Combine(_root, "a.txt");
        _files.AddFile(file, "a");

        ErrorOr<TextReplaceResult> result = new FileReplacer(Scope())
            .Replace(Selection(["."]), Replacement("a", "x"), dryRun: false, encodingOverride: Encoding.Unicode);

        Assert.False(result.IsError);
        byte[] bytes = _files.ReadBytes(file);
        Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes[..2]);
        Assert.Equal("x", Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Fact(DisplayName = "替换不递归处理替换文本")]
    public void ReplaceDoesNotRecurseReplacementText()
    {
        string file = Path.Combine(_root, "a.txt");
        _files.AddFile(file, "a");

        TextReplaceResult result = Run(["."], Replacement("a", "aa"));

        Assert.Equal(1, result.Replacements);
        Assert.Equal("aa", _files.ReadText(file));
    }

    private FileScope Scope() => new(ResolvedPath.FromAbsolute(_root), "工作目录", _files);

    private static ToolFilePathAccess DenyAccess() => new([], [".kuroe", ".git"]);

    private TextReplaceResult Run(
        IReadOnlyList<string> paths,
        TextReplacement replacement,
        bool dryRun = false,
        ToolFilePathAccess? access = null,
        IReadOnlyList<string>? include = null,
        IReadOnlyList<string>? exclude = null)
    {
        ErrorOr<TextReplaceResult> result = new FileReplacer(Scope(), access)
            .Replace(Selection(paths, include, exclude), replacement, dryRun, encodingOverride: null);
        Assert.False(result.IsError);

        return result.Value;
    }

    private static FileSelection Selection(
        IReadOnlyList<string> paths,
        IReadOnlyList<string>? include = null,
        IReadOnlyList<string>? exclude = null)
    {
        ErrorOr<FileSelection> selection = FileSelection.Create(paths, include, exclude);
        Assert.False(selection.IsError);

        return selection.Value;
    }

    private static TextReplacement Replacement(string pattern, string replacement)
    {
        ErrorOr<TextQuery> query = TextQuery.Create(pattern);
        Assert.False(query.IsError);
        ErrorOr<TextReplacement> text = TextReplacement.Create(query.Value, replacement);
        Assert.False(text.IsError);

        return text.Value;
    }
}
