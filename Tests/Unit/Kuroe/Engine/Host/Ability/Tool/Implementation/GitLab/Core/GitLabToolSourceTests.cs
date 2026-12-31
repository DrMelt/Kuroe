using System.Text.Json;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.Host.Ability.GitLab.Configuration;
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

namespace Kuroe.Host.Ability.Tool.Implementation.GitLab.Tests;

/// <summary>GitLab 工具源：按工具面创建函数并调用访问令牌 API。</summary>
public sealed class GitLabToolSourceTests
{
    private static readonly ToolPath ReadProject = new("gitlab/read/GetProject");
    private static readonly ToolPath CreateIssue = new("gitlab/write/CreateIssue");

    [Fact(DisplayName = "工具源提供七个 GitLab 工具定义")]
    public void SourceProvidesSevenDefinitions()
    {
        GitLabToolSource source = new(new RecordingClient());

        Assert.Equal(7, source.Definitions.Count);
        Assert.Contains(source.Definitions, definition => definition.Path == ReadProject);
        Assert.Contains(source.Definitions, definition => definition.Path == CreateIssue);
    }

    [Fact(DisplayName = "已声明权限时只提供权限范围内的工具")]
    public void PermissionsHideDisallowedTools()
    {
        GitLabToolSource source = new(
            new RecordingClient(),
            new Dictionary<string, GitLabPermissionLevel>
            {
                ["read_api"] = GitLabPermissionLevel.Read,
            });

        Assert.Equal(4, source.Definitions.Count);
        Assert.DoesNotContain(source.Definitions, definition => definition.Path.Value.StartsWith("gitlab/write/", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "只创建本轮工具面白名单内的函数")]
    public void OnlyWhitelistedFunctionsAreCreated()
    {
        GitLabToolSource source = new(new RecordingClient());
        ToolContext context = Context([ReadProject]);

        IReadOnlyList<ToolFunction> functions = source.Create(context);

        ToolFunction function = Assert.Single(functions);
        Assert.Equal(ReadProject, function.Definition.Path);
    }

    [Fact(DisplayName = "读取项目调用 GitLab API 并返回 JSON 响应")]
    public async Task ReadProjectCallsApiAndReturnsJson()
    {
        RecordingClient client = new()
        {
            Response = new GitLabApiResponse(200, """{"path_with_namespace":"group/project"}"""),
        };
        GitLabToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([ReadProject])));

        ErrorOr<ToolPayload> result = await function.InvokeAsync(
            Arguments(("namespace", "group"), ("project", "project")),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : string.Empty);
        Assert.Equal("/projects/group%2Fproject", client.LastPath);
        Assert.Equal("group/project", result.Value.Data.GetProperty("project").GetString());
        Assert.Equal(200, result.Value.Data.GetProperty("statusCode").GetInt32());
    }

    [Fact(DisplayName = "输入 schema 按操作列出字段与必填项")]
    public void SchemaExposesOperationFields()
    {
        GitLabToolSource source = new(new RecordingClient());
        ToolDefinition createIssue = source.Definitions.First(definition => definition.Path == CreateIssue);
        JsonElement properties = createIssue.InputSchema.Json.GetProperty("properties");
        JsonElement required = createIssue.InputSchema.Json.GetProperty("required");

        Assert.True(properties.TryGetProperty("namespace", out _));
        Assert.True(properties.TryGetProperty("project", out _));
        Assert.True(properties.TryGetProperty("title", out _));
        Assert.True(properties.TryGetProperty("description", out _));
        Assert.Contains(required.EnumerateArray(), item => item.GetString() == "title");
        Assert.Contains(required.EnumerateArray(), item => item.GetString() == "namespace");
    }

    [Fact(DisplayName = "缺少项目参数与未知参数被拒绝且不调用 API")]
    public async Task MissingAndUnknownArgumentsAreRejected()
    {
        RecordingClient client = new();
        GitLabToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([ReadProject])));

        ErrorOr<ToolPayload> missing = await function.InvokeAsync(
            Arguments(("namespace", "group")),
            TestContext.Current.CancellationToken);
        ErrorOr<ToolPayload> unknown = await function.InvokeAsync(
            Arguments(("namespace", "group"), ("project", "project"), ("unexpected", "x")),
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
            Response = new GitLabApiResponse(201, """{"iid":1}"""),
        };
        GitLabToolSource source = new(client);
        ToolFunction function = Assert.Single(source.Create(Context([CreateIssue])));

        await function.InvokeAsync(
            Arguments(("namespace", "group"), ("project", "project"), ("title", "Bug"), ("description", "详情")),
            TestContext.Current.CancellationToken);

        Assert.Equal("POST", client.LastMethod);
        Assert.Equal("/projects/group%2Fproject/issues", client.LastPath);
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

    private sealed class RecordingClient : IGitLabApiClient
    {
        public GitLabApiResponse Response { get; init; } = new(200, "{}");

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
            return Task.FromResult((ErrorOr<GitLabApiResponse>)Response);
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
