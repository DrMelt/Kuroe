using System.Text;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>一个文本文件的内容与编码：原文与原文行索引。
/// 搜索与批量替换都在原文上进行，换行符按普通字符参与匹配。</summary>
public sealed class TextFileContent
{
    private readonly Encoding _encoding;
    private readonly int[] _lineStarts;

    private TextFileContent(string original, Encoding encoding)
    {
        Original = original;
        _encoding = encoding;
        _lineStarts = BuildLineStarts(original);
    }

    /// <summary>文件原文，保留原有换行。</summary>
    public string Original { get; }

    /// <summary>按原文下标取行号与行内偏移，行号从 1 起，偏移从 0 起。</summary>
    /// <param name="index">原文下标，允许等于原文长度。</param>
    public TextFilePosition Position(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Original.Length);

        int line = Array.BinarySearch(_lineStarts, index);
        if (line < 0)
        {
            line = ~line - 1;
        }

        return new TextFilePosition(line + 1, index - _lineStarts[line]);
    }

    /// <summary>按原文范围取子串。</summary>
    /// <param name="start">起始下标。</param>
    /// <param name="length">字符数。</param>
    public string OriginalSlice(int start, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(start, Original.Length - length);

        return Original.Substring(start, length);
    }

    /// <summary>读取文本文件。二进制文件与读取失败返回错误。</summary>
    public static ErrorOr<TextFileContent> Read(IResolvedFile file)
    {
        try
        {
            return TextFileProbe.Detect(file) is { } format
                ? Read(file, format)
                : ToolErrors.ReadFailed("文件是二进制文件。");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取失败：{ex.Message}");
        }
    }

    /// <summary>按已识别的格式读取文本文件。读取失败返回错误。</summary>
    public static ErrorOr<TextFileContent> Read(IResolvedFile file, TextFileFormat format)
    {
        try
        {
            byte[] bytes = file.ReadBytes();
            if (bytes.Length < format.PreambleLength)
            {
                return ToolErrors.ReadFailed("文件长度小于 BOM 长度。");
            }

            string original = format.Encoding.GetString(
                bytes,
                format.PreambleLength,
                bytes.Length - format.PreambleLength);

            return new TextFileContent(original, format.Encoding);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            return ToolErrors.ReadFailed($"读取失败：{ex.Message}");
        }
    }

    /// <summary>按文件作用域读取文本文件。</summary>
    public static ErrorOr<TextFileContent> Read(IFileScope scope, ResolvedPath file)
    {
        ErrorOr<IResolvedFile> resolved = scope.File(PathArgument.FromResolved(file));

        return resolved.IsError
            ? ToolErrors.ReadFailed($"读取失败：{resolved.FirstError.Description}")
            : Read(resolved.Value);
    }

    /// <summary>按文件作用域与已识别格式读取文本文件。</summary>
    public static ErrorOr<TextFileContent> Read(
        IFileScope scope,
        ResolvedPath file,
        TextFileFormat format)
    {
        ErrorOr<IResolvedFile> resolved = scope.File(PathArgument.FromResolved(file));

        return resolved.IsError
            ? ToolErrors.ReadFailed($"读取失败：{resolved.FirstError.Description}")
            : Read(resolved.Value, format);
    }

    /// <summary>按替换条件替换原文，匹配在原文上进行，替换文本原样写入，未匹配内容保持原样。</summary>
    /// <param name="replacement">替换条件。</param>
    public TextFileReplacement Replace(TextReplacement replacement)
    {
        List<TextMatchReplacement> matches = [.. replacement.Pattern.Replace(Original, replacement.Replacement)];
        if (matches.Count == 0)
        {
            return new TextFileReplacement(Original, 0, []);
        }

        var result = new StringBuilder(Original.Length);
        List<int> starts = [];
        int last = 0;
        foreach (TextMatchReplacement match in matches)
        {
            result.Append(Original, last, match.Index - last);
            result.Append(match.Text);
            last = match.Index + match.Length;
            starts.Add(match.Index);
        }

        result.Append(Original, last, Original.Length - last);

        return new TextFileReplacement(result.ToString(), matches.Count, [.. LinesOf(starts).Distinct()]);
    }

    /// <summary>取每个匹配起始位置在原文中的行号，行号从 1 起。matches 须按起始位置升序。</summary>
    private List<int> LinesOf(IReadOnlyList<int> matches)
    {
        List<int> lines = [];
        foreach (int match in matches)
        {
            lines.Add(Position(match).Line);
        }

        return lines;
    }

    /// <summary>把内容写回文件。encodingOverride 为 null 时使用读取时的编码与 BOM。</summary>
    public ErrorOr<Success> Write(IResolvedFile file, string content, Encoding? encodingOverride) =>
        file.Write(content, encodingOverride ?? _encoding, append: false);

    /// <summary>按文件作用域把内容写回文件。</summary>
    public ErrorOr<Success> Write(
        IFileScope scope,
        ResolvedPath file,
        string content,
        Encoding? encodingOverride)
    {
        ErrorOr<IResolvedFile> resolved = scope.File(PathArgument.FromResolved(file));

        return resolved.IsError
            ? resolved.ErrorsOrEmptyList
            : Write(resolved.Value, content, encodingOverride);
    }

    /// <summary>建立原文各行起始下标，CRLF、CR 与 LF 都识别为行终止符。</summary>
    private static int[] BuildLineStarts(string text)
    {
        List<int> starts = [0];
        for (int index = 0; index < text.Length; index++)
        {
            if (text[index] == '\r')
            {
                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    index++;
                }

                starts.Add(index + 1);
            }
            else if (text[index] == '\n')
            {
                starts.Add(index + 1);
            }
        }

        return [.. starts];
    }
}
