using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.GitLab;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Runner.GitLab.Tests;

/// <summary>GitLab 执行运行器与执行报告解码器。</summary>
public sealed class GitLabExecutionRunnerTests
{
    [Fact(DisplayName = "执行字段占位符后调用 API 并返回 JSON 内容")]
    public async Task ExecuteExpandsFieldsCallsApiAndReturnsContent()
    {
        FakeClient client = new() { Response = new GitLabApiResponse(200, """{"ok":true}""") };
        GitLabExecutionParameters parameters = new()
        {
            Operation = GitLabOperation.CreateIssue,
            Namespace = "group",
            Project = "project",
            Fields = new Dictionary<string, string> { ["title"] = "Bug {编号}", ["description"] = "正文" },
            Variables = new Dictionary<string, string> { ["编号"] = "号码" },
        };
        GitLabExecutionRunner runner = new(parameters, client, new Entry(Input(("号码", "42"))), TestTime.Clock());

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : string.Empty);
        Assert.Equal("""{"ok":true}""", result.Value.Content);
        Assert.Equal("POST", client.LastMethod);
        Assert.Equal("/projects/group%2Fproject/issues", client.LastPath);
        Assert.Contains("42", client.LastBody ?? string.Empty, StringComparison.Ordinal);
        GitLabExecutionReportPayload report = GitLabReportCodec.Decode(Assert.IsType<ExecutionPayload>(runner.Data.Find(GitLabExecutionReports.Format)));
        Assert.Equal(ExecutionReportPhase.Succeeded, report.Phase);
        Assert.Equal(200, report.StatusCode);
    }

    [Fact(DisplayName = "占位符值中的花括号不会被二次展开")]
    public async Task PlaceholderValuesAreNotExpandedTwice()
    {
        FakeClient client = new() { Response = new GitLabApiResponse(200, "{}") };
        GitLabExecutionParameters parameters = new()
        {
            Operation = GitLabOperation.CreateIssue,
            Namespace = "group",
            Project = "project",
            Fields = new Dictionary<string, string> { ["title"] = "Bug {编号}" },
            Variables = new Dictionary<string, string> { ["编号"] = "号码" },
        };
        GitLabExecutionRunner runner = new(
            parameters,
            client,
            new Entry(Input(("号码", "{编号} 原样"))),
            TestTime.Clock());

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : string.Empty);
        using JsonDocument body = JsonDocument.Parse(client.LastBody ?? string.Empty);
        Assert.Equal("Bug {编号} 原样", body.RootElement.GetProperty("title").GetString());
    }

    [Fact(DisplayName = "API 失败时给出带状态码的失败报告")]
    public async Task ApiFailurePublishesFailureReport()
    {
        FakeClient client = new() { Error = GitLabErrors.Api(404, "请求失败，状态码 404。") };
        GitLabExecutionRunner runner = new(
            new GitLabExecutionParameters { Operation = GitLabOperation.GetProject, Namespace = "group", Project = "project" },
            client,
            new Entry(Input()),
            TestTime.Clock());

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(TestContext.Current.CancellationToken);

        result.AssertErrorCode(GitLabErrorCodes.Api);
        GitLabExecutionReportPayload report = GitLabReportCodec.Decode(Assert.IsType<ExecutionPayload>(runner.Data.Find(GitLabExecutionReports.Format)));
        Assert.Equal(ExecutionReportPhase.Failed, report.Phase);
        Assert.Equal("group/project", report.Project);
        Assert.Equal(404, report.StatusCode);
    }

    [Fact(DisplayName = "变量端口未连接时给出参数错误")]
    public async Task UnconnectedVariablePortFailsWithArgumentError()
    {
        FakeClient client = new();
        GitLabExecutionParameters parameters = new()
        {
            Operation = GitLabOperation.CreateIssue,
            Namespace = "group",
            Project = "project",
            Fields = new Dictionary<string, string> { ["title"] = "Bug {编号}" },
            Variables = new Dictionary<string, string> { ["编号"] = "号码" },
        };
        GitLabExecutionRunner runner = new(parameters, client, new Entry(Input()), TestTime.Clock());

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(TestContext.Current.CancellationToken);

        result.AssertErrorCode(GitLabErrorCodes.Operation);
        Assert.Null(client.LastPath);
    }

    [Fact(DisplayName = "报告解码器输出 GitLab 报告字段")]
    public void DecoderReturnsGitLabReportFields()
    {
        ExecutionPayload payload = GitLabReportCodec.Encode(new GitLabExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "CreateIssue",
            "group/project",
            201,
            TimeSpan.FromMilliseconds(50),
            null));
        GitLabExecutionReportDecoder decoder = new();

        ErrorOr<ExecutionReportData> decoded = decoder.Decode(
            ExecutionSnapshots.With(GitLabExecutionReports.Executor, ExecutionData.Of(payload)));

        Assert.False(decoded.IsError, decoded.IsError ? decoded.FirstError.Description : string.Empty);
        Assert.Equal("gitlab", decoded.Value.Kind);
        Assert.Equal("CreateIssue", decoded.Value.Fields.First(field => field.Key == "operation").Value is ExecutionReportValue.Text text ? text.Value : null);
        Assert.Equal("group/project", decoded.Value.Fields.First(field => field.Key == "project").Value is ExecutionReportValue.Text project ? project.Value : null);
    }

    [Fact(DisplayName = "报告解码器在缺少报告时返回格式错误")]
    public void DecoderRejectsMissingReport()
    {
        GitLabExecutionReportDecoder decoder = new();

        ErrorOr<ExecutionReportData> decoded = decoder.Decode(
            ExecutionSnapshots.With(GitLabExecutionReports.Executor, ExecutionData.Empty));

        decoded.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    private static ExecutionRequest Input(params (string Port, string Text)[] values) =>
        new(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("node"),
            GitLabExecutionReports.Executor,
            [],
            [.. values.Select(pair => new ExecutionInputValue(new ExecutionPortName(pair.Port), pair.Text, null))],
            []);

    private sealed class FakeClient : IGitLabApiClient
    {
        public GitLabApiResponse Response { get; init; } = new(200, "{}");

        public Error? Error { get; init; }

        public string? LastMethod { get; private set; }

        public string? LastPath { get; private set; }

        public string? LastBody { get; private set; }

        public Task<ErrorOr<GitLabApiResponse>> SendAsync(
            string method,
            string path,
            string? body = null,
            CancellationToken cancellationToken = default)
        {
            LastMethod = method;
            LastPath = path;
            LastBody = body;
            return Task.FromResult(Error is { } error ? (ErrorOr<GitLabApiResponse>)error : Response);
        }
    }

    private sealed class Entry(ExecutionRequest request) : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        public ExecutionRequest Request => request;

        public ExecutionStatus ReadStatus() => new(new ExecutionStepId("node"), ExecutionState.Running, [], null);

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) => throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() => throw new NotSupportedException();

        public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendContent(string format, string label, string delta)
        {
        }

        public void ReportProgress(string text)
        {
        }
    }
}
