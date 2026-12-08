using ErrorOr;
using Files.Shared;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Runtime;

namespace Kuroe.Host.Ability.Runner.File;

/// <summary>文件读取节点的一次执行：按路径变量解析路径并读取文件，内容作为产出。</summary>
internal sealed class FileReadExecutionRunner(
    FileExecutionParameters parameters,
    IWorkspaceFiles files,
    IExecutionRequestEntry requests,
    TimeProvider time)
    : FileExecutionRunner(parameters, files, requests, FileExecutionReports.ReadExecutor, time)
{
    /// <inheritdoc/>
    public override Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            Publish(ExecutionReportPhase.Interrupted, "读取", string.Empty, 0, false, null, "执行被中断。");
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (ResolveTarget(out string fullPath) is { } failure)
        {
            return Task.FromResult(Failure("读取", failure));
        }

        if (Files.DirectoryExists(fullPath))
        {
            return Task.FromResult(Failure("读取", $"读取 {Parameters.Path} 失败：目标是目录。"));
        }

        if (!Files.FileExists(fullPath))
        {
            return Task.FromResult(Failure("读取", $"读取 {Parameters.Path} 失败：文件不存在。"));
        }

        Publish(ExecutionReportPhase.Started, "读取", fullPath, 0, false, null, null);

        FileContent.FileReadContent content;
        try
        {
            content = FileContent.Read(Files, fullPath, Parameters.MaxChars);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Publish(ExecutionReportPhase.Interrupted, "读取", fullPath, 0, false, null, "执行被中断。");
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Task.FromResult(Failure("读取", ex));
        }

        ReportProgress($"读取 {Parameters.Path}");
        Publish(
            ExecutionReportPhase.Succeeded,
            "读取",
            fullPath,
            content.Text.Length,
            content.Truncated,
            rejection: null,
            detail: null);

        return Task.FromResult<ErrorOr<ExecutionOutput>>(ExecutionOutput.FromContent(content.Text));
    }
}