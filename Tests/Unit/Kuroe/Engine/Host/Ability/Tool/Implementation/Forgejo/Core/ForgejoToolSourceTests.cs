using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.Host.Ability.Forgejo.Configuration;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Tool.Implementation.Forgejo.Tests;

/// <summary>Forgejo 工具源：按工具面创建函数并调用访问令牌 API。</summary>
public sealed class ForgejoToolSourceTests
{
    private static readonly ToolPath ReadRepository = new("forgejo/read/GetRepository");
    private static readonly ToolPath CreateIssue = new("forgejo/write/CreateIssue");

    [Fact(DisplayName = "工具源提供八个 Forgejo 工具定义")]
    public void SourceProvidesEightDefinitions()
    {
        ForgejoToolSource source = new(new RecordingClient());

        Assert.Equal(8, source.Definitions.Count);
        Assert.Contains(source.Definitions, definition => definition.Path == ReadRepository);
        Assert.Contains(source.Definitions, definition => definition.Path == CreateIssue);
    }

    [Fact(DisplayName = "已声明权限时只提供权限范围内的工具")]
    public void PermissionsHideDisallowedTools()
    {
        ForgejoToolSource source = new(
            new RecordingClient(),
            new Dictionary<string, ForgejoPermissionLevel>
            {
                ["issue"] = ForgejoPermissionLevel.Read,
            });

        Assert.Equal(2, source.Definitions.Count);
        Assert.DoesNotContain(source.Definitions, definition => definition.Path.Value.StartsWith("forgejo/write/", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "只创建本轮工具面白名单内的函数")]
    public void OnlyWhitelistedFunctionsAreCreated()
    {
        ForgejoToolSource source = new(new RecordingClient());
        ToolContext context = Context([ReadRepository]);

        IReadOnlyList<ToolFunction> functions = source.Create(context);

        ToolFunction function = Assert.Single(functions);
        Assert.Equal(ReadRepository, function.Definition.Path);
    }

    [Fact(DisplayName = "读取仓库调用 Forgejo API 并返回 JSON 响应")]
    public async Task ReadRepositoryCallsApiAndReturnsJson()
    {
        RecordingClient client = new()
        {
            Response = new ForgejoApiResponse(200, """{"full_name":"acme/app"}"""),
        };
        ForgejoToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([ReadRepository])));

        ErrorOr<ToolPayload> result = await function.InvokeAsync(
            Arguments(("owner", "acme"), ("repository", "app")),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : string.Empty);
        Assert.Equal("/repos/acme/app", client.LastPath);
        Assert.Equal("acme/app", result.Value.Data.GetProperty("repository").GetString());
        Assert.Equal(200, result.Value.Data.GetProperty("statusCode").GetInt32());
    }

    [Fact(DisplayName = "输入 schema 按操作列出字段与必填项")]
    public void SchemaExposesOperationFields()
    {
        ForgejoToolSource source = new(new RecordingClient());
        ToolDefinition createIssue = source.Definitions.First(definition => definition.Path == CreateIssue);
        JsonElement properties = createIssue.InputSchema.Json.GetProperty("properties");
        JsonElement required = createIssue.InputSchema.Json.GetProperty("required");

        Assert.True(properties.TryGetProperty("owner", out _));
        Assert.True(properties.TryGetProperty("repository", out _));
        Assert.True(properties.TryGetProperty("title", out _));
        Assert.True(properties.TryGetProperty("body", out _));
        Assert.Contains(required.EnumerateArray(), item => item.GetString() == "title");
        Assert.Contains(required.EnumerateArray(), item => item.GetString() == "owner");
    }

    [Fact(DisplayName = "缺少仓库参数与未知参数被拒绝且不调用 API")]
    public async Task MissingAndUnknownArgumentsAreRejected()
    {
        RecordingClient client = new();
        ForgejoToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([ReadRepository])));

        ErrorOr<ToolPayload> missing = await function.InvokeAsync(
            Arguments(("owner", "acme")),
            TestContext.Current.CancellationToken);
        ErrorOr<ToolPayload> unknown = await function.InvokeAsync(
            Arguments(("owner", "acme"), ("repository", "app"), ("unexpected", "x")),
            TestContext.Current.CancellationToken);

        missing.AssertErrorCode("Tool.Argument");
        unknown.AssertErrorCode("Tool.Argument");
        Assert.Null(client.LastPath);
    }

    [Fact(DisplayName = "创建 Issue 使用 POST 与 JSON 正文")]
    public async Task CreateIssueUsesPostAndBody()
    {
        RecordingClient client = new()
        {
            Response = new ForgejoApiResponse(201, """{"number":1}"""),
        };
        ForgejoToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([CreateIssue])));

        await function.InvokeAsync(
            Arguments(("owner", "acme"), ("repository", "app"), ("title", "Bug"), ("body", "详情")),
            TestContext.Current.CancellationToken);

        Assert.Equal("POST", client.LastMethod);
        Assert.Equal("/repos/acme/app/issues", client.LastPath);
        Assert.Contains("\"title\":\"Bug\"", client.LastBody ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "创建提交状态使用状态字段而不是 status")]
    public async Task CreateCommitStatusUsesStateField()
    {
        RecordingClient client = new()
        {
            Response = new ForgejoApiResponse(201, """{"state":"success"}"""),
        };
        ForgejoToolSource source = new(client);
        ToolPath path = new("forgejo/write/CreateCommitStatus");
        ToolFunction function = Assert.Single(source.Create(Context([path])));

        ErrorOr<ToolPayload> result = await function.InvokeAsync(
            Arguments(
                ("owner", "acme"),
                ("repository", "app"),
                ("sha", "0123456789abcdef"),
                ("status", "success")),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : string.Empty);
        Assert.Equal("/repos/acme/app/statuses/0123456789abcdef", client.LastPath);
        Assert.Contains("\"state\":\"success\"", client.LastBody ?? string.Empty, StringComparison.Ordinal);
    }

    private static ToolContext Context(ToolPath[] paths) =>
        new(
            new FakePorts(),
            new Dictionary<string, IReadOnlyDictionary<string, ExecutionPortName>>(),
            new FakeEntry(),
            1,
            1,
            paths);

    private static ToolCallArguments Arguments(params (string Name, object Value)[] values) =>
        new(values.ToDictionary(pair => pair.Name, pair => (object?)pair.Value));

    private sealed class RecordingClient : IForgejoApiClient
    {
        public ForgejoApiResponse Response { get; init; } = new(200, "{}");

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
            return Task.FromResult((ErrorOr<ForgejoApiResponse>)Response);
        }
    }

    private sealed class FakePorts : IExecutionPortAccess
    {
        public IReadOnlyList<ExecutionOutputPort> Outputs => [];

        public string? Text(ExecutionPortName port) => null;
    }

    private sealed class FakeEntry : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        public ExecutionRequest Request => new(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("node"),
            new ExecutorIdentity("test.executor"),
            [],
            [],
            []);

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
