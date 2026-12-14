using System.Text;
using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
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
        int fromLine,
        int? toLine,
        int characterBudget)
    {
        if (fromLine < 1)
        {
            return ToolErrors.Argument("起始行号从 1 起。");
        }

        if (toLine is { } end && end < fromLine)
        {
            return ToolErrors.Argument("结束行号不能小于起始行号。");
        }

        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        try
        {
            using StreamReader reader = new(Files.OpenRead(Path.Value));
            SourceLineReadResult read = SourceLineReader.Read(
                reader,
                fromLine,
                toLine,
                characterBudget);
            if (read.Lines.Count == 0 && read.ToBeyondEnd && fromLine > 1)
            {
                return ToolErrors.Argument($"起始行 {fromLine} 超出文件长度，该范围没有内容。");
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
        int characterBudget)
    {
        if (tail < 1)
        {
            return ToolErrors.Argument($"参数 tail 要大于 0，收到 {tail}。");
        }

        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        try
        {
            using StreamReader reader = new(Files.OpenRead(Path.Value));

            return SourceLineReader.ReadTail(reader, tail, characterBudget);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {Display} 失败：{ex.Message}");
        }
    }
}