using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Composition.Tool;
using Kuroe.Host.Platform;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Xunit;

namespace Kuroe.Host.Composition.Tests.Tool;

/// <summary>执行级工具工厂的 MCP 动态工具：合并函数与可用定义，准备失败返回错误并释放连接。</summary>
public sealed class KuroeToolFactoryMcpTests
{
    [Fact(DisplayName = "MCP 动态工具函数与可用定义并入工具面")]
    public async Task DynamicMcpToolsJoinTheProvisionAndAvailableDefinitions()
    {
        RecordingToolSource source = new(Definition("group/one"));
        FakeSession session = new();
        McpToolProvider mcp = new([new McpServerDefinition("files", McpTransportKind.Stdio)], new FakeConnector(session), TestTime.Clock());
        KuroeToolFactory factory = new(
            new ToolRegistry([source]),
            new ToolFacePolicy([]),
            KuroePaths.At(FixedTestRoot.Of("kuroe-tool-factory-mcp-tests")),
            new InMemoryWorkspaceFiles(),
            mcp);
        LlmExecutionParameters parameters = new(
            null,
            ["group/one", "mcp/files"],
            [],
            new Dictionary<string, IReadOnlyDictionary<string, string>>(),
            null);

        ErrorOr<ToolProvision> created = await factory.CreateAsync(
            new Entry(Request()),
            parameters,
            TestContext.Current.CancellationToken);

        Assert.False(created.IsError, string.Join("；", created.Errors));
        ToolProvision provision = created.Value;
        Assert.Equal(
            ["group/one", "mcp/files/read"],
            provision.Functions.Select(function => function.Definition.Path.Value));
        Assert.Equal(
            ["group/one", "mcp/files/read"],
            source.Context!.AvailableDefinitions.Select(definition => definition.Path.Value));
        await provision.Disposal!.DisposeAsync();
        Assert.Equal(1, session.DisposeCount);
    }

    [Fact(DisplayName = "MCP 发现失败时返回错误并释放连接")]
    public async Task DiscoveryFailureReturnsErrorAndReleasesConnection()
    {
        FakeSession session = new() { ListError = new IOException("列表失败") };
        McpToolProvider mcp = new([new McpServerDefinition("files", McpTransportKind.Stdio)], new FakeConnector(session), TestTime.Clock());
        KuroeToolFactory factory = new(
            new ToolRegistry([]),
            new ToolFacePolicy([]),
            KuroePaths.At(FixedTestRoot.Of("kuroe-tool-factory-mcp-tests")),
            new InMemoryWorkspaceFiles(),
            mcp);
        LlmExecutionParameters parameters = new(
            null,
            ["mcp/files"],
            [],
            new Dictionary<string, IReadOnlyDictionary<string, string>>(),
            null);

        ErrorOr<ToolProvision> created = await factory.CreateAsync(
            new Entry(Request()),
            parameters,
            TestContext.Current.CancellationToken);

        created.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Equal(1, session.DisposeCount);
    }

    [Fact(DisplayName = "存在任务目录时 MCP 工作目录取任务目录")]
    public async Task ExistingTaskDirectoryIsTheDefaultMcpWorkingDirectory()
    {
        string root = FixedTestRoot.Of("kuroe-tool-factory-mcp-tests-task");
        KuroePaths paths = KuroePaths.At(root);
        string owner = new TaskId(1).Value;
        string taskDirectory = Path.Combine(paths.TasksDirectory, owner);
        InMemoryWorkspaceFiles files = new();
        files.AddDirectory(taskDirectory);
        RecordingConnector connector = new(new FakeSession());
        McpToolProvider mcp = new(
            [new McpServerDefinition("files", McpTransportKind.Stdio)],
            connector,
            TestTime.Clock());
        KuroeToolFactory factory = new(new ToolRegistry([]), new ToolFacePolicy([]), paths, files, mcp);
        LlmExecutionParameters parameters = new(
            null,
            ["mcp/files"],
            [],
            new Dictionary<string, IReadOnlyDictionary<string, string>>(),
            null);

        ErrorOr<ToolProvision> created = await factory.CreateAsync(
            new Entry(Request(owner)),
            parameters,
            TestContext.Current.CancellationToken);

        Assert.False(created.IsError, string.Join("；", created.Errors));
        Assert.Equal(taskDirectory, Assert.Single(connector.Servers).WorkingDirectory);
        await created.Value.Disposal!.DisposeAsync();
    }

    [Fact(DisplayName = "没有任务目录的对话执行默认取工作区根")]
    public async Task DialogueWithoutTaskDirectoryFallsBackToWorkspaceRoot()
    {
        string root = FixedTestRoot.Of("kuroe-tool-factory-mcp-tests-dialogue");
        RecordingConnector connector = new(new FakeSession());
        McpToolProvider mcp = new(
            [new McpServerDefinition("files", McpTransportKind.Stdio)],
            connector,
            TestTime.Clock());
        KuroeToolFactory factory = new(
            new ToolRegistry([]),
            new ToolFacePolicy([]),
            KuroePaths.At(root),
            new InMemoryWorkspaceFiles(),
            mcp);
        LlmExecutionParameters parameters = new(
            null,
            ["mcp/files"],
            [],
            new Dictionary<string, IReadOnlyDictionary<string, string>>(),
            null);

        ErrorOr<ToolProvision> created = await factory.CreateAsync(
            new Entry(Request(new TaskId(1).Value)),
            parameters,
            TestContext.Current.CancellationToken);

        Assert.False(created.IsError, string.Join("；", created.Errors));
        Assert.Equal(root, Assert.Single(connector.Servers).WorkingDirectory);
        await created.Value.Disposal!.DisposeAsync();
    }

    [Fact(DisplayName = "节点 ToolPorts 映射 root 覆盖 MCP 默认任务工作目录")]
    public async Task ToolPortsRootOverridesTheTaskDirectory()
    {
        string root = FixedTestRoot.Of("kuroe-tool-factory-mcp-tests-ports");
        KuroePaths paths = KuroePaths.At(root);
        string owner = new TaskId(1).Value;
        InMemoryWorkspaceFiles files = new();
        files.AddDirectory(Path.Combine(paths.TasksDirectory, owner));
        string workspace = Path.Combine(root, "workspace-copy");
        RecordingConnector connector = new(new FakeSession());
        McpToolProvider mcp = new(
            [new McpServerDefinition("files", McpTransportKind.Stdio)],
            connector,
            TestTime.Clock());
        KuroeToolFactory factory = new(new ToolRegistry([]), new ToolFacePolicy([]), paths, files, mcp);
        ExecutionRequest request = Request(
            owner,
            new Dictionary<ExecutionPortName, string> { [new ExecutionPortName("工作区")] = workspace });
        LlmExecutionParameters parameters = new(
            null,
            ["mcp/files"],
            [],
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["mcp/files"] = new Dictionary<string, string> { [PathVariables.RootName] = "工作区" },
            },
            null);

        ErrorOr<ToolProvision> created = await factory.CreateAsync(
            new Entry(request),
            parameters,
            TestContext.Current.CancellationToken);

        Assert.False(created.IsError, string.Join("；", created.Errors));
        Assert.Equal(workspace, Assert.Single(connector.Servers).WorkingDirectory);
        await created.Value.Disposal!.DisposeAsync();
    }

    private static ToolDefinition Definition(string path) =>
        new(new ToolPath(path), "测试工具", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

    private static ExecutionRequest Request(string owner = "1", IReadOnlyDictionary<ExecutionPortName, string>? texts = null) =>
        new(
            new ExecutionOwnerId(owner),
            new ExecutionStepId("流程/节点"),
            LlmExecutionReports.Executor,
            [],
            texts is null
                ? []
                : [.. texts.Select(pair => new ExecutionInputValue(pair.Key, pair.Value, null))],
            []);

    private sealed class RecordingToolSource(params ToolDefinition[] definitions) : IToolSource
    {
        public IReadOnlyList<ToolDefinition> Definitions { get; } = definitions;

        public ToolContext? Context { get; private set; }

        public IReadOnlyList<ToolFunction> Create(ToolContext context)
        {
            Context = context;

            return
            [
                .. Definitions
                    .Where(definition => context.Allows(definition.Path))
                    .Select(definition => ToolFunction.Bind(definition, () => ToolPayload.Empty)),
            ];
        }
    }

    private sealed class FakeConnector(FakeSession session) : IMcpServerConnector
    {
        public Task<IMcpToolSession> ConnectAsync(McpServerDefinition server, CancellationToken cancellationToken) =>
            Task.FromResult<IMcpToolSession>(session);
    }

    private sealed class RecordingConnector(FakeSession session) : IMcpServerConnector
    {
        public List<McpServerDefinition> Servers { get; } = [];

        public Task<IMcpToolSession> ConnectAsync(McpServerDefinition server, CancellationToken cancellationToken)
        {
            Servers.Add(server);

            return Task.FromResult<IMcpToolSession>(session);
        }
    }

    private sealed class FakeSession() : IMcpToolSession
    {
        public int DisposeCount { get; private set; }

        public Exception? ListError { get; init; }

        public ValueTask<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(CancellationToken cancellationToken)
        {
            if (ListError is { } error)
            {
                throw error;
            }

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

    private sealed class Entry(ExecutionRequest request) : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => request;

        public ExecutionStatus ReadStatus() => throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            throw new NotSupportedException();

        public void AppendEntry(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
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
