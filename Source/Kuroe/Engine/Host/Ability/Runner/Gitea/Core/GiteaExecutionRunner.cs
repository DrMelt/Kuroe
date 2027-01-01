using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Gitea;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.Host.Ability.Gitea.Configuration;
using Kuroe.Host.Platform;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;

namespace Kuroe.Host.Ability.Runner.Gitea;

/// <summary>Gitea 节点执行器：展开字段占位符、按访问令牌调用 Gitea API，把结果作为执行器文本输出。</summary>
internal sealed class GiteaExecutionRunner(
    GiteaExecutionParameters parameters,
    IGiteaApiClient client,
    IExecutionRequestEntry requests,
    TimeProvider time) : IExecutionRunner
{
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly ExecutionDataSource _data = new(GiteaExecutionReports.Executor);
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
        if (!GiteaRepository.TryParse($"{parameters.Owner}/{parameters.Repository}", out GiteaRepository? parsed)
            || parsed is null)
        {
            return Failure(GiteaErrors.InvalidOperation("仓库参数不合法。"), null);
        }

        GiteaRepository repository = parsed;
        ErrorOr<IReadOnlyDictionary<string, string>> expanded =
            ExpandFields(parameters.Fields, parameters.Variables, _requests.Request);
        if (expanded.IsError)
        {
            return Failure(expanded.FirstError, null);
        }

        ErrorOr<GiteaOperationRequest> request =
            GiteaOperationRequests.Build(parameters.Operation, repository, expanded.Value);
        if (request.IsError)
        {
            return Failure(request.FirstError, null);
        }

        _requests.ReportProgress($"Gitea {GiteaOperationRequests.Name(parameters.Operation)} {repository.FullName}");
        Publish(ExecutionReportPhase.Started, repository.FullName, null, null, null);

        DateTimeOffset startedAt = _time.GetUtcNow();
        try
        {
            ErrorOr<GiteaApiResponse> response = await client.SendAsync(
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
                _requests.AppendContent(GiteaRecordFormats.Progress, "Gitea", content);
            }
            else
            {
                _requests.AppendEntry(GiteaRecordFormats.Progress, "Gitea", "无返回内容。", string.Empty);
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
                return GiteaErrors.InvalidOperation($"Gitea 字段变量 {variable} 未连接或为空。");
            }

            inputs[variable] = text;
        }

        Dictionary<string, string> values = [];
        foreach ((string name, string value) in fields)
        {
            string? missing = PathTemplate.Placeholders(value)
                .FirstOrDefault(placeholder => !inputs.ContainsKey(placeholder));
            if (missing is not null)
            {
                return GiteaErrors.InvalidOperation($"字段 {name} 的占位符 {{{missing}}} 没有对应变量映射。");
            }

            values[name] = PathTemplate.Expand(value, inputs);
        }

        return values;
    }

    private ErrorOr<ExecutionOutput> Failure(Error error, string? repository, TimeSpan? elapsed = null)
    {
        _requests.AppendEntry(GiteaRecordFormats.Problem, "Gitea", error.Description, string.Empty, ProcessRecordLevel.Warning);
        Publish(
            ExecutionReportPhase.Failed,
            repository ?? string.Empty,
            GiteaErrors.StatusCode(error),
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
        _data.Put(GiteaReportCodec.Encode(new GiteaExecutionReportPayload(
            phase,
            GiteaOperationRequests.Name(parameters.Operation),
            repository,
            statusCode,
            elapsed,
            detail)));
}
