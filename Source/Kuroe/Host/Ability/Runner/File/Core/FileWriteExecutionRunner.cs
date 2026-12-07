using ErrorOr;
using Files.Shared;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Runtime;

namespace Kuroe.Host.Ability.Runner.File;

/// <summary>文件写入节点的一次执行：把唯一的文本输入内容写入文件，写入内容作为产出。</summary>
internal sealed class FileWriteExecutionRunner(
    FileExecutionParameters parameters,
    IWorkspaceFiles files,
    IExecutionRequestEntry requests,
    TimeProvider time)
    : FileExecutionRunner(parameters, files, requests, FileExecutionReports.WriteExecutor, time)
{
    /// <inheritdoc/>
    public override Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            Publish(ExecutionReportPhase.Interrupted, "写入", string.Empty, 0, false, null, "执行被中断。");
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (ResolveTarget(out string fullPath) is { } failure)
        {
            return Task.FromResult(Failure("写入", failure));
        }

        if (Files.DirectoryExists(fullPath))
        {
            return Task.FromResult(Failure("写入", $"写入 {Parameters.Path} 失败：目标是目录。"));
        }

        Publish(ExecutionReportPhase.Started, "写入", fullPath, 0, false, null, null);

        string content = Content();
        FileContent.FileWriteContent written;
        try
        {
            written = FileContent.Write(Files, fullPath, content, Parameters.MaxChars);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Publish(ExecutionReportPhase.Interrupted, "写入", fullPath, 0, false, null, "执行被中断。");
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Task.FromResult(Failure("写入", ex));
        }

        if (!written.Written)
        {
            return Task.FromResult(Failure("写入", written.Rejection ?? "写入未执行。", written.Rejection));
        }

        ReportProgress($"写入 {Parameters.Path}");
        Publish(
            ExecutionReportPhase.Succeeded,
            "写入",
            fullPath,
            content.Length,
            truncated: false,
            rejection: null,
            detail: null);

        return Task.FromResult<ErrorOr<ExecutionOutput>>(ExecutionOutput.FromContent(content));
    }

    /// <summary>取写入内容端口的内容，路径变量端口不算内容端口。</summary>
    private string Content()
    {
        HashSet<string> variablePorts = [.. Parameters.Variables.Values];
        ExecutionInputPort? port = Requests.InputPorts.FirstOrDefault(candidate =>
            candidate.Kind == ExecutionPortKind.Text && !variablePorts.Contains(candidate.Name.Value));

        return port is { } content ? Requests.Text(content.Name) ?? string.Empty : string.Empty;
    }
}