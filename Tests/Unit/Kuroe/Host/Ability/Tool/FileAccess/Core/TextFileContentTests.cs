using System.Text;
using ErrorOr;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Tests;

/// <summary>文本文件内容：编码与 BOM 保持、原文匹配、原文换行与行索引。</summary>
public sealed class TextFileContentTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kuroe-tests", Guid.NewGuid().ToString("N"));
    private readonly InMemoryWorkspaceFiles _files = new();

    [Fact(DisplayName = "读取与写入保留 UTF-8 BOM")]
    public void ReadAndWritePreserveUtf8Bom()
    {
        string file = Path.Combine(_root, "bom.txt");
        _files.AddFile(file, "你好", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("你", "我"));
        ErrorOr<Success> written = content.Write(Scope(), ResolvedPath.FromAbsolute(file), change.Text, null);

        Assert.False(written.IsError);
        Assert.Equal("你好", content.Original);
        Assert.Equal(1, change.Replacements);
        byte[] bytes = _files.ReadBytes(file);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Equal("我好", new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3));
    }

    [Fact(DisplayName = "读取与写入保留 UTF-16 BOM")]
    public void ReadAndWritePreserveUtf16Bom()
    {
        string file = Path.Combine(_root, "utf16.txt");
        _files.AddFile(file, "内容", Encoding.Unicode);

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("内", "外"));
        ErrorOr<Success> written = content.Write(Scope(), ResolvedPath.FromAbsolute(file), change.Text, null);

        Assert.False(written.IsError);
        byte[] bytes = _files.ReadBytes(file);
        Assert.Equal(new byte[] { 0xFF, 0xFE }, bytes[..2]);
        Assert.Equal("外容", Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Fact(DisplayName = "读取与写入保留 UTF-16BE BOM")]
    public void ReadAndWritePreserveUtf16beBom()
    {
        string file = Path.Combine(_root, "utf16be.txt");
        _files.AddFile(file, "内容", Encoding.BigEndianUnicode);

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("内", "外"));
        ErrorOr<Success> written = content.Write(Scope(), ResolvedPath.FromAbsolute(file), change.Text, null);

        Assert.False(written.IsError);
        byte[] bytes = _files.ReadBytes(file);
        Assert.Equal(new byte[] { 0xFE, 0xFF }, bytes[..2]);
        Assert.Equal("外容", Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Fact(DisplayName = "读取与写入保留 UTF-32 BOM")]
    public void ReadAndWritePreserveUtf32Bom()
    {
        string file = Path.Combine(_root, "utf32.txt");
        _files.AddFile(file, "内容", Encoding.UTF32);

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("内", "外"));
        ErrorOr<Success> written = content.Write(Scope(), ResolvedPath.FromAbsolute(file), change.Text, null);

        Assert.False(written.IsError);
        byte[] bytes = _files.ReadBytes(file);
        Assert.Equal(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }, bytes[..4]);
        Assert.Equal("外容", Encoding.UTF32.GetString(bytes, 4, bytes.Length - 4));
    }

    [Fact(DisplayName = "替换在 CRLF 原文上跨行匹配")]
    public void ReplaceMatchesMultilineTextAcrossCrlf()
    {
        string file = Path.Combine(_root, "crlf.txt");
        _files.AddFile(file, "one\r\ntwo\r\nthree");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("one\r\ntwo", "ONE\r\nTWO"));

        Assert.Equal(1, change.Replacements);
        Assert.Equal("ONE\r\nTWO\r\nthree", change.Text);
    }

    [Fact(DisplayName = "替换不把 LF 模式归一为 CRLF")]
    public void ReplaceDoesNotNormalizeLineEndings()
    {
        string file = Path.Combine(_root, "crlf.txt");
        _files.AddFile(file, "one\r\ntwo");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("one\ntwo", "ONE\nTWO"));

        Assert.Equal(0, change.Replacements);
        Assert.Equal("one\r\ntwo", change.Text);
    }

    [Fact(DisplayName = "替换保留未触及的混合换行")]
    public void ReplacePreservesUntouchedMixedNewlines()
    {
        string file = Path.Combine(_root, "mixed.txt");
        _files.AddFile(file, "a\r\nb\nc\r\n");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("b", "B"));

        Assert.Equal("a\r\nB\nc\r\n", change.Text);
    }

    [Fact(DisplayName = "替换保留 replacement 的原文换行")]
    public void ReplaceKeepsReplacementNewlines()
    {
        string file = Path.Combine(_root, "style.txt");
        _files.AddFile(file, "a\r\nb");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("a", "x\ny"));

        Assert.Equal("x\ny\r\nb", change.Text);
    }

    [Fact(DisplayName = "CR 文件中的 replacement 换行保持原文")]
    public void ReplaceKeepsReplacementNewlinesInCrFiles()
    {
        string file = Path.Combine(_root, "cr.txt");
        _files.AddFile(file, "a\rb");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("a", "x\ny"));

        Assert.Equal("x\ny\rb", change.Text);
    }

    [Fact(DisplayName = "没有换行的文件中的 replacement 换行保持原文")]
    public void ReplaceKeepsReplacementNewlinesWithoutFileNewlines()
    {
        string file = Path.Combine(_root, "flat.txt");
        _files.AddFile(file, "a");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("a", "x\ny"));

        Assert.Equal("x\ny", change.Text);
    }

    [Fact(DisplayName = "替换返回不重叠的替换")]
    public void ReplaceReturnsNonOverlappingReplacements()
    {
        string file = Path.Combine(_root, "overlap.txt");
        _files.AddFile(file, "aaaa");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("aa", "b"));

        Assert.Equal(2, change.Replacements);
        Assert.Equal("bb", change.Text);
    }

    [Fact(DisplayName = "替换区分大小写并遵循内联大小写选项")]
    public void ReplaceIsCaseSensitiveAndHonorsInlineRegexCase()
    {
        string file = Path.Combine(_root, "case.txt");
        _files.AddFile(file, "Needle");

        TextFileContent content = Read(file);

        Assert.Equal(0, content.Replace(Replacement("needle", "x")).Replacements);
        Assert.Equal(1, content.Replace(Replacement("(?i)needle", "x", regex: true)).Replacements);
    }

    [Fact(DisplayName = "替换返回匹配起始行")]
    public void ReplaceReturnsMatchStartLines()
    {
        string file = Path.Combine(_root, "lines.txt");
        _files.AddFile(file, "a\nb\na");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("a", "x"));

        Assert.Equal([1, 3], change.Lines);
    }

    [Fact(DisplayName = "同一行多个匹配时替换只保留一行")]
    public void ReplaceKeepsOneLineForMultipleMatchesOnTheSameLine()
    {
        string file = Path.Combine(_root, "same-line.txt");
        _files.AddFile(file, "a a");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("a", "x"));

        Assert.Equal(2, change.Replacements);
        Assert.Equal([1], change.Lines);
    }

    [Fact(DisplayName = "文本替换展开正则分组引用")]
    public void ReplaceExpandsRegexGroupReferences()
    {
        string file = Path.Combine(_root, "regex.txt");
        _files.AddFile(file, "abc123");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("([a-z]+)(\\d+)", "$2-$1", regex: true));

        Assert.Equal("123-abc", change.Text);
        Assert.Equal(1, change.Replacements);
        Assert.Equal([1], change.Lines);
    }

    [Fact(DisplayName = "替换展开匹配文本中的原文换行")]
    public void ReplaceExpandsRawNewlinesInMatchText()
    {
        string file = Path.Combine(_root, "crlf-regex.txt");
        _files.AddFile(file, "one a\r\nb two");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("a(\r\n)b", "X$1Y", regex: true));

        Assert.Equal("one X\r\nY two", change.Text);
        Assert.Equal(1, change.Replacements);
        Assert.Equal([1], change.Lines);
    }

    [Fact(DisplayName = "替换在零宽正则匹配处插入")]
    public void ReplaceInsertsOnAZeroWidthRegexMatch()
    {
        string file = Path.Combine(_root, "anchor.txt");
        _files.AddFile(file, "ab");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("$", "X", regex: true));

        Assert.Equal("abX", change.Text);
        Assert.Equal(1, change.Replacements);
        Assert.Equal([1], change.Lines);
    }

    [Fact(DisplayName = "替换在末尾换行的原文美元位置插入")]
    public void ReplaceInsertsAtRawDollarPositionsOfATrailingNewline()
    {
        string file = Path.Combine(_root, "trailing.txt");
        _files.AddFile(file, "a\r\n");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("$", "X", regex: true));

        Assert.Equal("a\rX\nX", change.Text);
        Assert.Equal(2, change.Replacements);
        Assert.Equal([1, 2], change.Lines);
    }

    [Fact(DisplayName = "替换返回不重叠的正则替换")]
    public void ReplaceReturnsNonOverlappingRegexReplacements()
    {
        string file = Path.Combine(_root, "overlap-regex.txt");
        _files.AddFile(file, "aaaa");

        TextFileContent content = Read(file);
        TextFileReplacement change = content.Replace(Replacement("aa", "b", regex: true));

        Assert.Equal("bb", change.Text);
        Assert.Equal(2, change.Replacements);
    }

    [Fact(DisplayName = "原文位置按 CRLF、CR 与 LF 给出行号")]
    public void PositionReportsLinesFromOriginalNewlines()
    {
        string file = Path.Combine(_root, "positions.txt");
        _files.AddFile(file, "a\r\nbc\rd\ne");

        TextFileContent content = Read(file);

        Assert.Equal(new TextFilePosition(1, 0), content.Position(0));
        Assert.Equal(new TextFilePosition(2, 0), content.Position(3));
        Assert.Equal(new TextFilePosition(3, 0), content.Position(6));
        Assert.Equal(new TextFilePosition(4, 0), content.Position(8));
        Assert.Equal(new TextFilePosition(4, 1), content.Position(9));
        Assert.Equal("bc", content.OriginalSlice(3, 2));
    }

    [Fact(DisplayName = "原文位置把末尾换行后的位置算作下一行")]
    public void PositionReportsTheTrailingLineAfterAFinalNewline()
    {
        string file = Path.Combine(_root, "trailing.txt");
        _files.AddFile(file, "a\r\n");

        TextFileContent content = Read(file);

        Assert.Equal(new TextFilePosition(2, 0), content.Position(3));
        Assert.Equal(string.Empty, content.OriginalSlice(3, 0));
    }

    [Fact(DisplayName = "读取拒绝二进制文件")]
    public void ReadRejectsBinaryFile()
    {
        string file = Path.Combine(_root, "binary.bin");
        _files.AddBytes(file, [0x00, 0x01, 0x02]);

        ErrorOr<TextFileContent> result = TextFileContent.Read(Scope(), ResolvedPath.FromAbsolute(file));

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.ReadFailed, result.FirstError.Code);
        Assert.Contains("二进制", result.FirstError.Description);
    }

    [Fact(DisplayName = "读取拒绝非法 UTF-8")]
    public void ReadRejectsInvalidUtf8()
    {
        string file = Path.Combine(_root, "invalid.txt");
        _files.AddBytes(file, [0x61, 0xFF, 0x62]);

        ErrorOr<TextFileContent> result = TextFileContent.Read(Scope(), ResolvedPath.FromAbsolute(file));

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.ReadFailed, result.FirstError.Code);
        Assert.Contains("读取失败", result.FirstError.Description);
    }

    [Fact(DisplayName = "文本文件读取拒绝缺失文件")]
    public void ReadRejectsMissingFile()
    {
        ErrorOr<TextFileContent> result = TextFileContent.Read(Scope(), ResolvedPath.FromAbsolute(Path.Combine(_root, "missing.txt")));

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.ReadFailed, result.FirstError.Code);
        Assert.Contains("读取失败", result.FirstError.Description);
    }

    private FileScope Scope() => new(ResolvedPath.FromAbsolute(_root), "工作目录", _files);

    private TextFileContent Read(string file)
    {
        ErrorOr<TextFileContent> result = TextFileContent.Read(Scope(), ResolvedPath.FromAbsolute(file));
        Assert.False(result.IsError);

        return result.Value;
    }

    /// <summary>按替换条件建立替换，regex 为真时按正则解释 pattern。</summary>
    private static TextReplacement Replacement(
        string pattern,
        string replacement,
        bool regex = false)
    {
        ErrorOr<TextQuery> query = TextQuery.Create(pattern, regex);
        Assert.False(query.IsError);
        ErrorOr<TextReplacement> result = TextReplacement.Create(query.Value, replacement);
        Assert.False(result.IsError);

        return result.Value;
    }
}