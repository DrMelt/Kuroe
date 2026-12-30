using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tests;

/// <summary>MCP 工作目录解析：默认任务工作目录、端口映射覆盖 root、模板展开、自定义变量与越界错误。</summary>
public sealed class McpWorkingDirectoryTests
{
    private static readonly string Workspace = FixedTestRoot.Of("mcp-working-directory-tests");

    [Fact(DisplayName = "未配置工作目录时取默认任务工作目录")]
    public async Task MissingWorkingDirectoryTakesTheDefaultTaskDirectory()
    {
        string task = Path.Combine(Workspace, ".kuroe", "tasks", "task-1");
        RecordingConnector connector = new();
        McpToolProvider provider = new(
            [new McpServerDefinition("files", McpTransportKind.Stdio)],
            connector,
            TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            new McpWorkingContext(Workspace, task, Values()),
            TestContext.Current.CancellationToken);

        Assert.False(prepared.IsError, string.Join("；", prepared.Errors));
        Assert.Equal(task, Assert.Single(connector.Servers).WorkingDirectory);
    }

    [Fact(DisplayName = "端口映射 root 覆盖默认工作目录且最长前缀优先")]
    public async Task RootMappingOverridesTheDefaultAndLongestPrefixWins()
    {
        string shared = Path.Combine(Workspace, "shared");
        string files = Path.Combine(Workspace, "files");
        RecordingConnector connector = new();
        McpToolProvider provider = new(
            [
                new McpServerDefinition("files", McpTransportKind.Stdio),
                new McpServerDefinition("other", McpTransportKind.Stdio),
            ],
            connector,
            TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp")],
            [],
            new McpWorkingContext(
                Workspace,
                Path.Combine(Workspace, ".kuroe", "tasks", "task-1"),
                Values(
                    ("mcp", new Dictionary<string, string?> { [PathVariables.RootName] = shared }),
                    ("mcp/files", new Dictionary<string, string?> { [PathVariables.RootName] = files }))),
            TestContext.Current.CancellationToken);

        Assert.False(prepared.IsError, string.Join("；", prepared.Errors));
        Assert.Equal(files, connector.Servers.Single(server => server.Name == "files").WorkingDirectory);
        Assert.Equal(shared, connector.Servers.Single(server => server.Name == "other").WorkingDirectory);
    }

    [Fact(DisplayName = "工作目录模板按 root 与自定义变量展开")]
    public async Task WorkingDirectoryTemplateExpandsRootAndCustomVariables()
    {
        string task = Path.Combine(Workspace, ".kuroe", "tasks", "task-1");
        string project = Path.Combine(Workspace, "project");
        RecordingConnector connector = new();
        McpToolProvider provider = new(
            [
                new McpServerDefinition("files", McpTransportKind.Stdio)
                {
                    WorkingDirectory = "{project}/src",
                },
            ],
            connector,
            TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            new McpWorkingContext(
                Workspace,
                task,
                Values(("mcp/files", new Dictionary<string, string?> { ["project"] = project }))),
            TestContext.Current.CancellationToken);

        Assert.False(prepared.IsError, string.Join("；", prepared.Errors));
        Assert.Equal(Path.Combine(project, "src"), Assert.Single(connector.Servers).WorkingDirectory);
    }

    [Fact(DisplayName = "相对工作目录按 root 的值解析")]
    public async Task RelativeWorkingDirectoryResolvesAgainstRoot()
    {
        string task = Path.Combine(Workspace, ".kuroe", "tasks", "task-1");
        RecordingConnector connector = new();
        McpToolProvider provider = new(
            [
                new McpServerDefinition("files", McpTransportKind.Stdio)
                {
                    WorkingDirectory = "sub",
                },
            ],
            connector,
            TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            new McpWorkingContext(Workspace, task, Values()),
            TestContext.Current.CancellationToken);

        Assert.False(prepared.IsError, string.Join("；", prepared.Errors));
        Assert.Equal(Path.Combine(task, "sub"), Assert.Single(connector.Servers).WorkingDirectory);
    }

    [Fact(DisplayName = "模板引用未映射变量时返回路径错误且不连接")]
    public async Task UnmappedTemplateVariableIsRejected()
    {
        RecordingConnector connector = new();
        McpToolProvider provider = new(
            [
                new McpServerDefinition("files", McpTransportKind.Stdio)
                {
                    WorkingDirectory = "{project}/src",
                },
            ],
            connector,
            TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            new McpWorkingContext(Workspace, Workspace, Values()),
            TestContext.Current.CancellationToken);

        prepared.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Contains("project", prepared.FirstError.Description, StringComparison.Ordinal);
        Assert.Empty(connector.Servers);
    }

    [Fact(DisplayName = "工作目录越出工作区时返回路径错误且释放已建立连接")]
    public async Task EscapingWorkingDirectoryIsRejectedAndReleasesConnections()
    {
        RecordingConnector connector = new();
        McpToolProvider provider = new(
            [
                new McpServerDefinition("first", McpTransportKind.Stdio),
                new McpServerDefinition("files", McpTransportKind.Stdio)
                {
                    WorkingDirectory = "../../../../outside",
                },
            ],
            connector,
            TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp")],
            [],
            new McpWorkingContext(
                Workspace,
                Path.Combine(Workspace, ".kuroe", "tasks", "task-1"),
                Values()),
            TestContext.Current.CancellationToken);

        prepared.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Contains("不是工作区内的合法路径", prepared.FirstError.Description, StringComparison.Ordinal);
        Assert.Single(connector.Servers);
        Assert.Equal(1, connector.Session.DisposeCount);
    }

    [Fact(DisplayName = "显式映射 root 但端口无值时返回路径错误")]
    public async Task ExplicitRootMappingWithoutValueIsRejected()
    {
        RecordingConnector connector = new();
        McpToolProvider provider = new(
            [new McpServerDefinition("files", McpTransportKind.Stdio)],
            connector,
            TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            new McpWorkingContext(
                Workspace,
                Workspace,
                Values(("mcp/files", new Dictionary<string, string?> { [PathVariables.RootName] = null }))),
            TestContext.Current.CancellationToken);

        prepared.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Contains("未连接或为空", prepared.FirstError.Description, StringComparison.Ordinal);
        Assert.Empty(connector.Servers);
    }

    private static Dictionary<string, IReadOnlyDictionary<string, string?>> Values(
        params (string Prefix, IReadOnlyDictionary<string, string?> Variables)[] entries) =>
        entries.ToDictionary(
            entry => entry.Prefix,
            entry => entry.Variables,
            StringComparer.Ordinal);

    private sealed class RecordingConnector : IMcpServerConnector
    {
        public FakeSession Session { get; } = new();

        public List<McpServerDefinition> Servers { get; } = [];

        public Task<IMcpToolSession> ConnectAsync(McpServerDefinition server, CancellationToken cancellationToken)
        {
            Servers.Add(server);

            return Task.FromResult<IMcpToolSession>(Session);
        }
    }

    private sealed class FakeSession : IMcpToolSession
    {
        public int DisposeCount { get; private set; }

        public ValueTask<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(CancellationToken cancellationToken)
        {
            JsonElement schema = JsonDocument.Parse("""{"type":"object"}""").RootElement.Clone();

            return ValueTask.FromResult<IReadOnlyList<McpToolDescriptor>>(
                [new McpToolDescriptor("read", "读", schema, null)]);
        }

        public ValueTask<McpCallResult> CallToolAsync(
            string name,
            IReadOnlyDictionary<string, object?> arguments,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(new McpCallResult([], null, false));

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            return ValueTask.CompletedTask;
        }
    }
}
