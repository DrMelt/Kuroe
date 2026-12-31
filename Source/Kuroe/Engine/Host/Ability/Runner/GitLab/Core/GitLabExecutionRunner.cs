using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.GitLab;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.GitLab.Configuration;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.GitLab;

/// <summary>GitLab 节点执行器：展开字段占位符、按访问令牌调用 GitLab API，把结果作为执行器文本输出。</summary>
internal sealed class GitLabExecutionRunner(
    GitLabExecutionParameters parameters,
    IGitLabApiClient client,
    IExecutionRequestEntry requests,
    TimeProvider time) : IExecutionRunner
{
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly ExecutionDataSource _data = new(GitLabExecutionReports.Executor);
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

    /// <inheritdoc/>
    public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(CancellationToken cancellationToken)
    {
        if (!GitLabProject.TryCreate(parameters.Namespace, parameters.Project, out GitLabProject? parsed)
            || parsed is null)
        {
            return Failure(GitLabErrors.InvalidOperation("项目参数不合法。"), null);
        }

        GitLabProject project = parsed;
        ErrorOr<IReadOnlyDictionary<string, string>> expanded =
            ExpandFields(parameters.Fields, parameters.Variables, _requests.Request);
        if (expanded.IsError)
        {
            return Failure(expanded.FirstError, null);
        }

        ErrorOr<GitLabOperationRequest> request =
            GitLabOperationRequests.Build(parameters.Operation, project, expanded.Value);
        if (request.IsError)
        {
            return Failure(request.FirstError, null);
        }

        _requests.ReportProgress($"GitLab {GitLabOperationRequests.Name(parameters.Operation)} {project.FullPath}");
        Publish(ExecutionReportPhase.Started, project.FullPath, null, null, null);

        DateTimeOffset startedAt = _time.GetUtcNow();
        try
        {
            ErrorOr<GitLabApiResponse> response = await client.SendAsync(
                request.Value.Method,
                request.Value.Path,
                request.Value.Body,
                cancellationToken).ConfigureAwait(false);
            TimeSpan elapsed = _time.GetUtcNow() - startedAt;
            if (response.IsError)
            {
                return Failure(response.FirstError, project.FullPath, elapsed);
            }

            JsonElement? json = response.Value.TryJson();
            string content = json is null ? response.Value.Body : json.Value.GetRawText();
            if (content.Length > 0)
            {
                _requests.AppendContent(GitLabRecordFormats.Progress, "GitLab", content);
            }
            else
            {
                _requests.AppendEntry(GitLabRecordFormats.Progress, "GitLab", "无返回内容。", string.Empty);
            }

            Publish(ExecutionReportPhase.Succeeded, project.FullPath, response.Value.StatusCode, elapsed, null);

            return ExecutionOutput.FromContent(content);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Publish(ExecutionReportPhase.Interrupted, project.FullPath, null, _time.GetUtcNow() - startedAt, "执行被中断。");
            throw;
        }
    }

    private static ErrorOr<IReadOnlyDictionary<string, string>> ExpandFields(
        IReadOnlyDictionary<string, string> fields,
        IReadOnlyDictionary<string, string> variables,
        ExecutionRequest request)
    {
        Dictionary<string, string> inputs = [];
        foreach ((string variable, string port) in variables)
        {
            string? text = request.Text(new ExecutionPortName(port));
            if (string.IsNullOrWhiteSpace(text))
            {
                return GitLabErrors.InvalidOperation($"GitLab 字段变量 {variable} 未连接或为空。");
            }

            inputs[variable] = text;
        }

        Dictionary<string, string> values = [];
        foreach ((string name, string value) in fields)
        {
            string expanded = value;
            foreach (string placeholder in PathTemplate.Placeholders(value))
            {
                if (!inputs.TryGetValue(placeholder, out string? replacement))
                {
                    return GitLabErrors.InvalidOperation($"字段 {name} 的占位符 {{{placeholder}}} 没有对应变量映射。");
                }

                expanded = expanded.Replace($"{{{placeholder}}}", replacement, StringComparison.Ordinal);
            }

            values[name] = expanded;
        }

        return values;
    }

    private ErrorOr<ExecutionOutput> Failure(Error error, string? project, TimeSpan? elapsed = null)
    {
        _requests.AppendEntry(GitLabRecordFormats.Problem, "GitLab", error.Description, string.Empty, ProcessRecordLevel.Warning);
        Publish(
            ExecutionReportPhase.Failed,
            project ?? string.Empty,
            GitLabErrors.StatusCode(error),
            elapsed,
            error.Description);

        return error;
    }

    private void Publish(
        ExecutionReportPhase phase,
        string project,
        int? statusCode,
        TimeSpan? elapsed,
        string? detail) =>
        _data.Put(GitLabReportCodec.Encode(new GitLabExecutionReportPayload(
            phase,
            GitLabOperationRequests.Name(parameters.Operation),
            project,
            statusCode,
            elapsed,
            detail)));
}
