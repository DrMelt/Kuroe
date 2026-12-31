using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.GitHub;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.GitHub;

/// <summary>GitHub 节点执行器：展开字段占位符、按安装身份调用 GitHub API，把结果作为执行器文本输出。</summary>
internal sealed class GitHubExecutionRunner(
    GitHubExecutionParameters parameters,
    IGitHubApiClient client,
    IExecutionRequestEntry requests,
    TimeProvider time) : IExecutionRunner
{
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly ExecutionDataSource _data = new(GitHubExecutionReports.Executor);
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
        if (!GitHubRepository.TryParse($"{parameters.Owner}/{parameters.Repository}", out GitHubRepository? parsed)
            || parsed is null)
        {
            return Failure(GitHubErrors.InvalidOperation("仓库参数不合法。"), null);
        }

        GitHubRepository repository = parsed;
        ErrorOr<IReadOnlyDictionary<string, string>> expanded =
            ExpandFields(parameters.Fields, parameters.Variables, _requests.Request);
        if (expanded.IsError)
        {
            return Failure(expanded.FirstError, null);
        }

        ErrorOr<GitHubOperationRequest> request =
            GitHubOperationRequests.Build(parameters.Operation, repository, expanded.Value);
        if (request.IsError)
        {
            return Failure(request.FirstError, null);
        }

        _requests.ReportProgress($"GitHub {GitHubOperationRequests.Name(parameters.Operation)} {repository.FullName}");
        Publish(ExecutionReportPhase.Started, repository.FullName, null, null, null);

        DateTimeOffset startedAt = _time.GetUtcNow();
        try
        {
            ErrorOr<GitHubApiResponse> response = await client.SendAsync(
                new GitHubInstallation(parameters.InstallationId),
                request.Value.Method,
                request.Value.Path,
                request.Value.Body,
                cancellationToken).ConfigureAwait(false);
            TimeSpan elapsed = _time.GetUtcNow() - startedAt;
            if (response.IsError)
            {
                return Failure(response.FirstError, repository.FullName, elapsed);
            }

            JsonElement? json = response.Value.TryJson();
            string content = json is null ? response.Value.Body : json.Value.GetRawText();
            if (content.Length > 0)
            {
                _requests.AppendContent(GitHubRecordFormats.Progress, "GitHub", content);
            }
            else
            {
                _requests.AppendEntry(GitHubRecordFormats.Progress, "GitHub", "无返回内容。", string.Empty);
            }

            Publish(ExecutionReportPhase.Succeeded, repository.FullName, response.Value.StatusCode, elapsed, null);

            return ExecutionOutput.FromContent(content);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Publish(ExecutionReportPhase.Interrupted, repository.FullName, null, _time.GetUtcNow() - startedAt, "执行被中断。");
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
                return GitHubErrors.InvalidOperation($"GitHub 字段变量 {variable} 未连接或为空。");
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
                    return GitHubErrors.InvalidOperation($"字段 {name} 的占位符 {{{placeholder}}} 没有对应变量映射。");
                }

                expanded = expanded.Replace($"{{{placeholder}}}", replacement, StringComparison.Ordinal);
            }

            values[name] = expanded;
        }

        return values;
    }

    private ErrorOr<ExecutionOutput> Failure(Error error, string? repository, TimeSpan? elapsed = null)
    {
        _requests.AppendEntry(GitHubRecordFormats.Problem, "GitHub", error.Description, string.Empty, ProcessRecordLevel.Warning);
        Publish(
            ExecutionReportPhase.Failed,
            repository ?? string.Empty,
            GitHubErrors.StatusCode(error),
            elapsed,
            error.Description);

        return error;
    }

    private void Publish(
        ExecutionReportPhase phase,
        string repository,
        int? statusCode,
        TimeSpan? elapsed,
        string? detail) =>
        _data.Put(GitHubReportCodec.Encode(new GitHubExecutionReportPayload(
            phase,
            GitHubOperationRequests.Name(parameters.Operation),
            repository,
            statusCode,
            elapsed,
            detail)));
}
