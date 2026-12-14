using FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using System.Text;
using ErrorOr;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;

namespace Kuroe.Kernel.TaskModel.Persistence.FileSystem;

/// <summary>任务存档的文件存储：每个任务一个文件，写入走原子替换，读取逐文件报告失败。</summary>
public sealed class FileTaskRecordStore(
    string directory,
    ITaskRecordCodec codec,
    IWorkspaceFiles files) : ITaskRecordStore
{
    private readonly string _directory = Path.GetFullPath(directory);
    private readonly ITaskRecordCodec _codec = codec;
    private readonly IWorkspaceFiles _files = files;

    /// <inheritdoc/>
    public TaskStoreReadResult ReadAll()
    {
        List<TaskRecord> records = [];
        List<TaskStoreFailure> failures = [];
        if (!_files.DirectoryExists(_directory))
        {
            return new TaskStoreReadResult(records, failures);
        }

        string[] candidates;
        try
        {
            candidates =
            [
                .. _files.Files(_directory)
                    .Where(file => file.EndsWith(_codec.FileExtension, StringComparison.Ordinal))
                    .OrderBy(Path.GetFileName, StringComparer.Ordinal),
            ];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failures.Add(new TaskStoreFailure(_directory, [Error.Failure(FlowErrorCodes.RecordRead, $"读取存档目录失败：{ex.Message}")]));

            return new TaskStoreReadResult(records, failures);
        }

        foreach (string file in candidates)
        {
            string text;
            try
            {
                text = ReadText(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failures.Add(new TaskStoreFailure(Path.GetFileName(file), [Error.Failure(FlowErrorCodes.RecordRead, $"读取存档失败：{ex.Message}")]));
                continue;
            }

            ErrorOr<TaskRecord> read = _codec.Read(text);
            if (read.IsError)
            {
                failures.Add(new TaskStoreFailure(Path.GetFileName(file), read.ErrorsOrEmptyList));
                continue;
            }

            records.Add(read.Value);
        }

        return new TaskStoreReadResult(records, failures);
    }

    /// <summary>读取一个存档文件。读取流共享读写与删除，使读取与另一次原子替换可以并行。</summary>
    private string ReadText(string file)
    {
        using StreamReader reader = new(_files.OpenRead(file), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        return reader.ReadToEnd();
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Write(TaskRecord record)
    {
        ErrorOr<string> text = _codec.Write(record);
        if (text.IsError)
        {
            return text.ErrorsOrEmptyList;
        }

        string path = Path.Combine(_directory, $"{record.Identity.Id.Value}{_codec.FileExtension}");
        try
        {
            _files.WriteTextAtomic(path, text.Value);

            return Result.Success;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [Error.Failure(FlowErrorCodes.RecordWrite, $"写入存档 {path} 失败：{ex.Message}")];
        }
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Delete(TaskId id)
    {
        string path = Path.Combine(_directory, $"{id.Value}{_codec.FileExtension}");
        try
        {
            _files.DeleteFile(path);

            return Result.Success;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [Error.Failure(FlowErrorCodes.RecordWrite, $"删除存档 {path} 失败：{ex.Message}")];
        }
    }
}
