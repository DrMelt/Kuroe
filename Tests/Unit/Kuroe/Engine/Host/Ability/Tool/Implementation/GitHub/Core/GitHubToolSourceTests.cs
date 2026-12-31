using System.Text.Json;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;
using ErrorOr;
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

namespace Kuroe.Host.Ability.Tool.Implementation.GitHub.Tests;

/// <summary>GitHub 工具源：按工具面创建函数并调用安装身份 API。</summary>
public sealed class GitHubToolSourceTests
{
    private static readonly ToolPath ReadRepository = new("github/read/GetRepository");
    private static readonly ToolPath CreateIssue = new("github/write/CreateIssue");

    [Fact(DisplayName = "工具源提供六个 GitHub 工具定义")]
    public void SourceProvidesSixDefinitions()
    {
        GitHubToolSource source = new(new RecordingClient());

        Assert.Equal(6, source.Definitions.Count);
        Assert.Contains(source.Definitions, definition => definition.Path == ReadRepository);
        Assert.Contains(source.Definitions, definition => definition.Path == CreateIssue);
    }

    [Fact(DisplayName = "已声明权限时只提供权限范围内的工具")]
    public void PermissionsHideDisallowedTools()
    {
        GitHubToolSource source = new(
            new RecordingClient(),
            new Dictionary<string, GitHubPermissionLevel>
            {
                ["contents"] = GitHubPermissionLevel.Read,
            });

        ToolDefinition definition = Assert.Single(source.Definitions);
        Assert.Equal("github/read/GetRepository", definition.Path.Value);
    }

    [Fact(DisplayName = "只创建本轮工具面白名单内的函数")]
    public void OnlyWhitelistedFunctionsAreCreated()
    {
        GitHubToolSource source = new(new RecordingClient());
        ToolContext context = Context([ReadRepository]);

        IReadOnlyList<ToolFunction> functions = source.Create(context);

        ToolFunction function = Assert.Single(functions);
        Assert.Equal(ReadRepository, function.Definition.Path);
    }

    [Fact(DisplayName = "读取仓库调用 GitHub API 并返回 JSON 响应")]
    public async Task ReadRepositoryCallsApiAndReturnsJson()
    {
        RecordingClient client = new()
        {
            Response = new GitHubApiResponse(200, """{"full_name":"octocat/Hello-World"}"""),
        };
        GitHubToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([ReadRepository])));

        ErrorOr<ToolPayload> result = await function.InvokeAsync(Arguments(("owner", "octocat"), ("repository", "Hello-World")), TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : string.Empty);
        Assert.Equal("/repos/octocat/Hello-World", client.LastPath);
        Assert.Equal("octocat/Hello-World", result.Value.Data.GetProperty("repository").GetString());
        Assert.Equal(200, result.Value.Data.GetProperty("statusCode").GetInt32());
    }

    [Fact(DisplayName = "输入 schema 按操作列出字段与必填项")]
    public void SchemaExposesOperationFields()
    {
        GitHubToolSource source = new(new RecordingClient());
        ToolDefinition createIssue = source.Definitions.First(definition => definition.Path == CreateIssue);
        JsonElement properties = createIssue.InputSchema.Json.GetProperty("properties");
        JsonElement required = createIssue.InputSchema.Json.GetProperty("required");

        Assert.True(properties.TryGetProperty("title", out _));
        Assert.True(properties.TryGetProperty("body", out _));
        Assert.Contains(required.EnumerateArray(), item => item.GetString() == "title");
        Assert.DoesNotContain(required.EnumerateArray(), item => item.GetString() == "body");
    }

    [Fact(DisplayName = "未知实参被拒绝且不调用 API")]
    public async Task UnknownArgumentIsRejected()
    {
        RecordingClient client = new();
        GitHubToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([ReadRepository])));

        ErrorOr<ToolPayload> result = await function.InvokeAsync(
            Arguments(("owner", "octocat"), ("repository", "Hello-World"), ("unexpected", "x")),
            TestContext.Current.CancellationToken);

        result.AssertErrorCode("Tool.Argument");
        Assert.Null(client.LastPath);
    }

    [Fact(DisplayName = "缺少仓库参数时拒绝且不调用 API")]
    public async Task MissingRepositoryArgumentsAreRejected()
    {
        RecordingClient client = new();
        GitHubToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([ReadRepository])));

        ErrorOr<ToolPayload> result = await function.InvokeAsync(Arguments(("owner", "octocat")), TestContext.Current.CancellationToken);

        result.AssertErrorCode("Tool.Argument");
        Assert.Null(client.LastPath);
    }

    [Fact(DisplayName = "创建 Issue 使用 POST 与 JSON 正文")]
    public async Task CreateIssueUsesPostAndBody()
    {
        RecordingClient client = new()
        {
            Response = new GitHubApiResponse(201, """{"number":1}"""),
        };
        GitHubToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([CreateIssue])));

        await function.InvokeAsync(Arguments(("owner", "o"), ("repository", "r"), ("title", "Bug"), ("body", "详情")), TestContext.Current.CancellationToken);

        Assert.Equal("POST", client.LastMethod);
        Assert.Equal("/repos/o/r/issues", client.LastPath);
        Assert.Contains("\"title\":\"Bug\"", client.LastBody ?? string.Empty, StringComparison.Ordinal);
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

    private sealed class RecordingClient : IGitHubApiClient
    {
        public GitHubApiResponse Response { get; init; } = new(200, "{}");

        public string? LastMethod { get; private set; }

        public string? LastPath { get; private set; }

        public string? LastBody { get; private set; }

        public Task<ErrorOr<GitHubApiResponse>> SendAsync(
            GitHubInstallation installation,
            string method,
            string path,
            string? body = null,
            CancellationToken cancellationToken = default)
        {
            LastMethod = method;
            LastPath = path;
            LastBody = body;
            return Task.FromResult((ErrorOr<GitHubApiResponse>)Response);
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
