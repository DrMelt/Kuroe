using ErrorOr;
using Process;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Command;

/// <summary>命令节点的一次执行：按命令变量展开执行目录与参数，执行一次命令并给出合并输出。失败原因随执行交回。</summary>
internal sealed class CommandExecutionRunner(
    CommandExecutionParameters parameters,
    IProcessRunner process,
    IExecutionRequestEntry requests,
    TimeProvider time) : IExecutionRunner
{
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly ExecutionDataSource _data = new(CommandExecutionReports.Executor);
    private readonly TimeProvider _time = time;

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

    /// <summary>执行一次命令，成功时给出合并输出。</summary>
    public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        ExecutionRequest request = _requests.Request;
        ErrorOr<CommandVariableValues> variables = CommandVariableExpansion.Resolve(
            parameters.Variables,
            port => request.Text(new ExecutionPortName(port)),
            parameters.RootDirectory);
        if (variables.IsError)
        {
            return Failure(variables.FirstError.Description, []);
        }

        string workingDirectory = variables.Value.BaseDirectory;
        if (parameters.WorkingPath is { Length: > 0 } workingPath)
        {
            ErrorOr<string> expanded = CommandVariableExpansion.ExpandWorkingPath(
                workingPath,
                variables.Value,
                parameters.RootDirectory);
            if (expanded.IsError)
            {
                return Failure(expanded.FirstError.Description, [], workingDirectory);
            }

            workingDirectory = expanded.Value;
        }

        ErrorOr<IReadOnlyList<string>> arguments = CommandVariableExpansion.ExpandArguments(
            parameters.Arguments,
            variables.Value.Variables);
        if (arguments.IsError)
        {
            return Failure(arguments.FirstError.Description, [], workingDirectory);
        }

        _requests.ReportProgress($"执行 {parameters.Program}");
        Publish(ExecutionReportPhase.Started, arguments.Value, workingDirectory, null, null, false, 0, truncated: false, null);

        DateTimeOffset startedAt = _time.GetUtcNow();
        ProcessResult result;
        try
        {
            result = await process.RunAsync(
                parameters.Program,
                arguments.Value,
                workingDirectory,
                TimeSpan.FromSeconds(parameters.TimeoutSeconds),
                cancellationToken).ConfigureAwait(false);
        }
        catch (ProcessStartException ex)
        {
            return Failure(ex.Message, arguments.Value, workingDirectory);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Publish(
                ExecutionReportPhase.Interrupted,
                arguments.Value,
                workingDirectory,
                _time.GetUtcNow() - startedAt,
                exitCode: null,
                timedOut: false,
                outputChars: 0,
                truncated: false,
                detail: "执行被中断。");
            throw;
        }

        TimeSpan elapsed = _time.GetUtcNow() - startedAt;
        string output = result.Output.TrimEnd();
        if (result.TimedOut)
        {
            return Failure(
                $"命令在 {parameters.TimeoutSeconds} 秒内未结束，已终止。",
                arguments.Value,
                workingDirectory,
                elapsed,
                timedOut: true);
        }

        string content = Truncate(output, out bool truncated);
        if (result.ExitCode != 0 && parameters.FailOnNonZeroExitCode)
        {
            return Failure(
                $"命令退出码 {result.ExitCode}：{FailureDetail(content, truncated)}",
                arguments.Value,
                workingDirectory,
                elapsed,
                result.ExitCode,
                outputChars: content.Length,
                truncated: truncated);
        }

        if (content.Length > 0)
        {
            _requests.AppendContent(CommandRecordFormats.Output, "输出", content);
            _requests.ReportProgress("输出");
        }
        else
        {
            _requests.AppendEntry(CommandRecordFormats.Output, "输出", "无输出。", string.Empty);
        }

        Publish(
            ExecutionReportPhase.Succeeded,
            arguments.Value,
            workingDirectory,
            elapsed,
            result.ExitCode,
            timedOut: false,
            outputChars: content.Length,
            truncated: truncated,
            detail: null);

        return ExecutionOutput.FromContent(content);
    }

    /// <summary>输出按声明上限截断，0 表示不限制，截断与否由标记给出。</summary>
    private string Truncate(string text, out bool truncated)
    {
        truncated = parameters.MaxChars > 0 && text.Length > parameters.MaxChars;

        return truncated ? text[..parameters.MaxChars] : text;
    }

    /// <summary>失败说明里的输出：没有输出时给出说明，输出被截断时附截断提示。</summary>
    private static string FailureDetail(string content, bool truncated) =>
        content.Length == 0 ? "无输出。" : truncated ? $"{content}…输出已截断" : content;

    /// <summary>记下失败原因与报告，给出失败的执行结果。</summary>
    private ErrorOr<ExecutionOutput> Failure(
        string message,
        IReadOnlyList<string> arguments,
        string? workingDirectory = null,
        TimeSpan? elapsed = null,
        int? exitCode = null,
        bool timedOut = false,
        int outputChars = 0,
        bool truncated = false)
    {
        _requests.AppendEntry(CommandRecordFormats.Problem, "命令", message, string.Empty, ProcessRecordLevel.Warning);
        Publish(
            ExecutionReportPhase.Failed,
            arguments,
            workingDirectory,
            elapsed,
            exitCode,
            timedOut,
            outputChars,
            truncated,
            message);

        return Error.Failure(CommandErrorCodes.Failed, message);
    }

    /// <summary>写出当前报告，报告变化经执行变更通知转给订阅者。</summary>
    private void Publish(
        ExecutionReportPhase phase,
        IReadOnlyList<string> arguments,
        string? workingDirectory,
        TimeSpan? elapsed,
        int? exitCode,
        bool timedOut,
        int outputChars,
        bool truncated,
        string? detail) =>
        _data.PublishReport(CommandReportCodec.Encode(new CommandExecutionReportPayload(
            phase,
            parameters.Program,
            arguments,
            workingDirectory,
            parameters.TimeoutSeconds,
            timedOut,
            exitCode,
            elapsed,
            outputChars,
            detail,
            truncated)));
}