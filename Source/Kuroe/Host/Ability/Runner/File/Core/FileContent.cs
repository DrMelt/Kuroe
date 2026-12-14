using System.Text;
using FileSystem.Contract;

namespace Kuroe.Host.Ability.Runner.File;

/// <summary>文件节点的读写：读取按字符上限截断，写入按字符上限拒绝并建立缺失的父目录。</summary>
internal static class FileContent
{
    /// <summary>读取被字符上限截断时追加的标记。</summary>
    internal const string TruncationMark = "…内容已截断";

    /// <summary>写回编码，UTF-8 不带 BOM。</summary>
    private static readonly UTF8Encoding Utf8 = new(false);

    /// <summary>读取文件，超出字符上限时截断并加标记。上限为 0 时不限制。</summary>
    internal static FileReadContent Read(IWorkspaceFiles files, string fullPath, int maxChars)
    {
        using StreamReader reader = new(files.OpenRead(fullPath));
        if (maxChars is <= 0 or int.MaxValue)
        {
            return new FileReadContent(reader.ReadToEnd(), Truncated: false);
        }

        char[] buffer = new char[maxChars + 1];
        int length = 0;
        while (length < buffer.Length)
        {
            int read = reader.Read(buffer, length, buffer.Length - length);
            if (read == 0)
            {
                break;
            }

            length += read;
        }

        return length <= maxChars
            ? new FileReadContent(new string(buffer, 0, length), Truncated: false)
            : new FileReadContent(string.Concat(buffer.AsSpan(0, maxChars), TruncationMark), Truncated: true);
    }

    /// <summary>覆盖写入整个文件，父目录缺失时建立。内容超出字符上限时不写入并给出拒绝原因，上限为 0 时不限制。</summary>
    internal static FileWriteContent Write(
        IWorkspaceFiles files,
        string fullPath,
        string content,
        int maxChars)
    {
        if (maxChars > 0 && content.Length > maxChars)
        {
            return new FileWriteContent(
                Written: false,
                $"写入内容超过上限 {maxChars} 字符，本次写入不执行。");
        }

        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            files.CreateDirectory(directory);
        }

        files.WriteText(fullPath, content, Utf8);

        return new FileWriteContent(Written: true, Rejection: null);
    }

    /// <summary>一次读取的内容与是否被字符上限截断。</summary>
    internal sealed record FileReadContent(string Text, bool Truncated);

    /// <summary>一次写入的结果：是否写入与拒绝原因，写入成功时拒绝原因为空。</summary>
    internal sealed record FileWriteContent(bool Written, string? Rejection);
}