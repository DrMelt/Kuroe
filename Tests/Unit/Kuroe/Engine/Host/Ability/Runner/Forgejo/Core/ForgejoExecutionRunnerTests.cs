using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Forgejo;
using Kuroe.Host.Ability.Forgejo.Client;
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

namespace Kuroe.Host.Ability.Runner.Forgejo.Tests;

/// <summary>Forgejo 执行运行器与执行报告解码器。</summary>
public sealed class ForgejoExecutionRunnerTests
{
    [Fact(DisplayName = "执行字段占位符后调用 API 并返回 JSON 内容")]
    public async Task ExecuteExpandsFieldsCallsApiAndReturnsContent()
    {
        FakeClient client = new() { Response = new ForgejoApiResponse(200, """{"ok":true}""") };
        ForgejoExecutionParameters parameters = new()
        {
            Operation = ForgejoOperation.CreateIssue,
            Owner = "acme",
            Repository = "app",
            Fields = new Dictionary<string, string> { ["title"] = "Bug {编号}", ["body"] = "正文" },
            Variables = new Dictionary<string, string> { ["编号"] = "号码" },
        };
        ForgejoExecutionRunner runner = new(parameters, client, new Entry(Input(("号码", "42"))), TestTime.Clock());

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : string.Empty);
        Assert.Equal("""{"ok":true}""", result.Value.Content);
        Assert.Equal("POST", client.LastMethod);
        Assert.Equal("/repos/acme/app/issues", client.LastPath);
        Assert.Contains("42", client.LastBody ?? string.Empty, StringComparison.Ordinal);
        ForgejoExecutionReportPayload report = ForgejoReportCodec.Decode(Assert.IsType<ExecutionPayload>(runner.Data.Find(ForgejoExecutionReports.Format)));
        Assert.Equal(ExecutionReportPhase.Succeeded, report.Phase);
        Assert.Equal(200, report.StatusCode);
        Assert.Equal("acme/app", report.Repository);
    }

    [Fact(DisplayName = "占位符值中的花括号不会被二次展开")]
    public async Task PlaceholderValuesAreNotExpandedTwice()
    {
        FakeClient client = new() { Response = new ForgejoApiResponse(200, "{}") };
        ForgejoExecutionParameters parameters = new()
        {
            Operation = ForgejoOperation.CreateIssue,
            Owner = "acme",
            Repository = "app",
            Fields = new Dictionary<string, string> { ["title"] = "Bug {编号}" },
            Variables = new Dictionary<string, string> { ["编号"] = "号码" },
        };
        ForgejoExecutionRunner runner = new(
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
        FakeClient client = new() { Error = ForgejoErrors.Api(404, "请求失败，状态码 404。") };
        ForgejoExecutionRunner runner = new(
            new ForgejoExecutionParameters { Operation = ForgejoOperation.GetRepository, Owner = "acme", Repository = "app" },
            client,
            new Entry(Input()),
            TestTime.Clock());

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(TestContext.Current.CancellationToken);

        result.AssertErrorCode(ForgejoErrorCodes.Api);
        ForgejoExecutionReportPayload report = ForgejoReportCodec.Decode(Assert.IsType<ExecutionPayload>(runner.Data.Find(ForgejoExecutionReports.Format)));
        Assert.Equal(ExecutionReportPhase.Failed, report.Phase);
        Assert.Equal("acme/app", report.Repository);
        Assert.Equal(404, report.StatusCode);
    }

    [Fact(DisplayName = "变量端口未连接时给出参数错误")]
    public async Task UnconnectedVariablePortFailsWithArgumentError()
    {
        FakeClient client = new();
        ForgejoExecutionParameters parameters = new()
        {
            Operation = ForgejoOperation.CreateIssue,
            Owner = "acme",
            Repository = "app",
            Fields = new Dictionary<string, string> { ["title"] = "Bug {编号}" },
            Variables = new Dictionary<string, string> { ["编号"] = "号码" },
        };
        ForgejoExecutionRunner runner = new(parameters, client, new Entry(Input()), TestTime.Clock());

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(TestContext.Current.CancellationToken);

        result.AssertErrorCode(ForgejoErrorCodes.Operation);
        Assert.Null(client.LastPath);
    }

    [Fact(DisplayName = "报告解码器输出 Forgejo 报告字段")]
    public void DecoderReturnsForgejoReportFields()
    {
        ExecutionPayload payload = ForgejoReportCodec.Encode(new ForgejoExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "CreateIssue",
            "acme/app",
            201,
            TimeSpan.FromMilliseconds(50),
            null));
        ForgejoExecutionReportDecoder decoder = new();

        ErrorOr<ExecutionReportData> decoded = decoder.Decode(
            ExecutionSnapshots.With(ForgejoExecutionReports.Executor, ExecutionData.Of(payload)));

        Assert.False(decoded.IsError, decoded.IsError ? decoded.FirstError.Description : string.Empty);
        Assert.Equal("forgejo", decoded.Value.Kind);
        Assert.Equal("CreateIssue", decoded.Value.Fields.First(field => field.Key == "operation").Value is ExecutionReportValue.Text text ? text.Value : null);
        Assert.Equal("acme/app", decoded.Value.Fields.First(field => field.Key == "repository").Value is ExecutionReportValue.Text repository ? repository.Value : null);
    }

    [Fact(DisplayName = "报告解码器在缺少报告时返回格式错误")]
    public void DecoderRejectsMissingReport()
    {
        ForgejoExecutionReportDecoder decoder = new();

        ErrorOr<ExecutionReportData> decoded = decoder.Decode(
            ExecutionSnapshots.With(ForgejoExecutionReports.Executor, ExecutionData.Empty));

        decoded.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    private static ExecutionRequest Input(params (string Port, string Text)[] values) =>
        new(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("node"),
            ForgejoExecutionReports.Executor,
            [],
            [.. values.Select(pair => new ExecutionInputValue(new ExecutionPortName(pair.Port), pair.Text, null))],
            []);

    private sealed class FakeClient : IForgejoApiClient
    {
        public ForgejoApiResponse Response { get; init; } = new(200, "{}");

        public Error? Error { get; init; }

        public string? LastMethod { get; private set; }

        public string? LastPath { get; private set; }

        public string? LastBody { get; private set; }

        public Task<ErrorOr<ForgejoApiResponse>> SendAsync(
            string method,
            string path,
            string? body = null,
            CancellationToken cancellationToken = default)
        {
            LastMethod = method;
            LastPath = path;
            LastBody = body;
            return Task.FromResult(Error is { } error ? (ErrorOr<ForgejoApiResponse>)error : Response);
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
