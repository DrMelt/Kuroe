using ErrorOr;
using Kuroe.Host.Platform;
using FileSystem.Contract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.File;

/// <summary>文件节点的一次执行：保存文件声明，路径解析、报告写出与失败说明由具体节点复用。</summary>
internal abstract class FileExecutionRunner(
    FileExecutionParameters parameters,
    IWorkspaceFiles files,
    IExecutionRequestEntry requests,
    ExecutorIdentity executor) : IExecutionRunner
{
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly ExecutionDataSource _data = new(executor);
    private readonly ExecutorIdentity _executor = executor;

    /// <summary>本节点的类型专属声明。</summary>
    protected FileExecutionParameters Parameters { get; } = parameters;

    /// <summary>本次执行使用的文件访问实现。</summary>
    protected IWorkspaceFiles Files { get; } = files;

    /// <summary>本次执行的请求入口。</summary>
    protected ExecutionRequest Requests => _requests.Request;

    /// <inheritdoc/>
    public ExecutorIdentity Executor => _data.Executor;

    /// <inheritdoc/>
    public ExecutionData Data => _data.Data;

    /// <inheritdoc/>
    public event Action? DataChanged
    {
        add => _data.DataChanged += value;
        remove => _data.DataChanged -= value;
    }

    /// <summary>执行一次文件读写，成功时给出内容。</summary>
    public abstract Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken);

    /// <summary>按路径变量解析文件路径，成功时给出工作区内的绝对路径。</summary>
    protected string? ResolveTarget(out string fullPath)
    {
        fullPath = string.Empty;

        ErrorOr<PathResolution> resolved = PathVariables.Resolve(
            Parameters.Variables,
            port => Requests.Text(new ExecutionPortName(port)),
            Parameters.RootDirectory);
        if (resolved.IsError)
        {
            return resolved.FirstError.Description;
        }

        ErrorOr<string> path = PathVariables.Expand(
            Parameters.Path,
            resolved.Value.Variables,
            resolved.Value.BaseDirectory,
            Parameters.RootDirectory,
            "Path");
        if (path.IsError)
        {
            return path.FirstError.Description;
        }

        fullPath = path.Value;

        return null;
    }

    /// <summary>记下执行进展。</summary>
    protected void ReportProgress(string text) =>
        _requests.AppendEntry(FileRecordFormats.Progress, "文件", text, string.Empty);

    /// <summary>按动作与结果写出报告，字节数取自目标文件的文件系统事实，取不到时为空。</summary>
    protected void Publish(
        ExecutionReportPhase phase,
        string action,
        string fullPath,
        int chars,
        bool truncated,
        string? rejection,
        string? detail)
    {
        FileExecutionReportPayload payload = new(
            phase,
            action,
            Parameters.Path,
            BytesOf(fullPath),
            chars,
            truncated,
            rejection,
            detail);

        _data.PublishReport(_executor == FileExecutionReports.ReadExecutor
            ? FileReportCodec.EncodeRead(payload)
            : FileReportCodec.EncodeWrite(payload));
    }

    /// <summary>记下失败原因并给出失败的执行结果，路径未解析或文件不可读时字节数为空。</summary>
    protected ErrorOr<ExecutionOutput> Failure(string action, string message, string? rejection = null)
    {
        _requests.AppendEntry(FileRecordFormats.Problem, "文件", message, string.Empty, ProcessRecordLevel.Warning);
        Publish(ExecutionReportPhase.Failed, action, string.Empty, 0, false, rejection, message);

        return Error.Failure(FileErrorCodes.Failed, message);
    }

    /// <summary>把文件系统异常转成失败结果，说明包含动作、路径与异常消息。</summary>
    protected ErrorOr<ExecutionOutput> Failure(string action, Exception exception) =>
        Failure(action, $"{action} {Parameters.Path} 失败：{exception.Message}");

    /// <summary>目标文件的字节数，文件不存在或不可访问时为空。</summary>
    private long? BytesOf(string fullPath)
    {
        if (fullPath.Length == 0)
        {
            return null;
        }

        try
        {
            return Files.FileExists(fullPath) ? Files.Inspect(fullPath).Size : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}