using System.Text;
using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>已解析文件的写入、事实与读取。</summary>
internal sealed class ResolvedFile(
    FileScope scope,
    IWorkspaceFiles files,
    ResolvedPath path,
    string display) : ResolvedEntry(scope, files, path, display), IResolvedFile
{
    public override bool IsDirectory => false;

    protected override void DeleteCore(bool recursive) => Files.DeleteFile(Path.Value);

    protected override void MoveCore(ResolvedPath target) => Files.MoveFile(Path.Value, target.Value);

    public ErrorOr<Success> Write(string content, Encoding encoding, bool append)
    {
        try
        {
            string? directory = System.IO.Path.GetDirectoryName(Path.Value);
            if (!string.IsNullOrEmpty(directory))
            {
                Files.CreateDirectory(directory);
            }

            if (append)
            {
                Files.AppendText(Path.Value, content, encoding);
            }
            else
            {
                Files.WriteText(Path.Value, content, encoding);
            }

            return Result.Success;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.WriteFailed($"写入 {Display} 失败：{ex.Message}");
        }
    }

    public ErrorOr<FileMetadata> Info()
    {
        try
        {
            FileFacts facts = Files.Inspect(Path.Value);

            return new FileMetadata(
                facts.Size,
                facts.Created,
                facts.LastWrite,
                facts.LastAccess,
                facts.Attributes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {Display} 信息失败：{ex.Message}");
        }
    }

    public Stream OpenRead() => Files.OpenRead(Path.Value);

    public byte[] ReadBytes() => Files.ReadBytes(Path.Value);

    public ErrorOr<SourceLineReadResult> ReadRange(
        int from,
        int? to,
        int characterBudget,
        int lineCharacterBudget)
    {
        if (from < 1)
        {
            return ToolErrors.Argument("起始行号 from 从 1 起。");
        }

        if (to is { } end && end < from)
        {
            return ToolErrors.Argument("结束行号 to 不能小于起始行号 from。");
        }

        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        if (lineCharacterBudget < 1)
        {
            return ToolErrors.Argument("单行字符预算必须大于 0。");
        }

        try
        {
            using StreamReader reader = new(Files.OpenRead(Path.Value));
            SourceLineReadResult read = SourceLineReader.Read(
                reader,
                from,
                to,
                characterBudget,
                lineCharacterBudget);
            if (read.Lines.Count == 0 && read.ToBeyondEnd && from > 1)
            {
                return ToolErrors.Argument($"起始行 {from} 超出文件长度，该范围没有内容。");
            }

            return read;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {Display} 失败：{ex.Message}");
        }
    }

    public ErrorOr<SourceLineReadResult> ReadTail(
        int tail,
        int characterBudget,
        int lineCharacterBudget)
    {
        if (tail < 1)
        {
            return ToolErrors.Argument($"参数 tail 要大于 0，收到 {tail}。");
        }

        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        if (lineCharacterBudget < 1)
        {
            return ToolErrors.Argument("单行字符预算必须大于 0。");
        }

        try
        {
            using StreamReader reader = new(Files.OpenRead(Path.Value));

            return SourceLineReader.ReadTail(reader, tail, characterBudget, lineCharacterBudget);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {Display} 失败：{ex.Message}");
        }
    }

    public ErrorOr<string> ReadRaw(int characterBudget)
    {
        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        try
        {
            using StreamReader reader = new(
                Files.OpenRead(Path.Value),
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true);
            StringBuilder text = new();
            char[] buffer = new char[4096];
            int remaining = characterBudget + 1;

            while (remaining > 0)
            {
                int read = reader.Read(buffer, 0, Math.Min(buffer.Length, remaining));
                if (read == 0)
                {
                    break;
                }

                text.Append(buffer, 0, read);
                remaining -= read;
            }

            return text.ToString();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {Display} 失败：{ex.Message}");
        }
    }
}