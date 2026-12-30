using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tests;

/// <summary>MCP 动态发现：按白名单连接并列出工具、映射定义与异步调用、错误与冲突、失败清理与重复准备不缓存。</summary>
public sealed class McpToolProviderTests
{
    private static readonly string Workspace = FixedTestRoot.Of("mcp-tool-provider-tests");

    private static readonly McpServerDefinition Files = new("files", McpTransportKind.Stdio);

    private static McpWorkingContext Working() => McpWorkingContext.At(Workspace);

    [Fact(DisplayName = "白名单涉及服务时连接并只生成放行的工具")]
    public async Task PrepareConnectsRequestedServerAndKeepsOnlyWhitelistedTools()
    {
        FakeConnector connector = new(new FakeSession(Tools()));
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read"), new ToolPath("ReportCannotComplete")],
            [],
            Working(), TestContext.Current.CancellationToken);

        Assert.False(prepared.IsError, string.Join("；", prepared.Errors));
        McpToolPreparation result = prepared.Value;
        Assert.Equal(1, connector.Connected);
        ToolDefinition definition = Assert.Single(result.Definitions);
        Assert.Equal(new ToolPath("mcp/files/read"), definition.Path);
        Assert.Equal("读文件", definition.Description);
        Assert.Equal("object", definition.InputSchema.Json.GetProperty("type").GetString());
        Assert.Equal("object", definition.ReturnSchema.Json.GetProperty("anyOf")[0].GetProperty("properties").GetProperty("data").GetProperty("type").GetString());
        Assert.Equal(new ToolPath("mcp/files/read"), Assert.Single(result.Functions).Definition.Path);
        await result.DisposeAsync();
        Assert.Equal(1, connector.Session.DisposeCount);
    }

    [Fact(DisplayName = "白名单不含 mcp 时不连接任何服务")]
    public async Task PrepareSkipsServersWhenWhitelistHasNoMcp()
    {
        FakeConnector connector = new(new FakeSession(Tools()));
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("file"), new ToolPath("mcp/filesX")],
            [],
            Working(), TestContext.Current.CancellationToken);

        Assert.False(prepared.IsError);
        Assert.Equal(0, connector.Connected);
        Assert.Empty(prepared.Value.Definitions);
    }

    [Fact(DisplayName = "白名单写完整工具路径也连接所属服务")]
    public async Task PrepareConnectsServerForAFullToolPath()
    {
        FakeConnector connector = new(new FakeSession(Tools()));
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken);

        Assert.False(prepared.IsError);
        Assert.Equal(1, connector.Connected);
        Assert.Single(prepared.Value.Functions);
    }

    [Fact(DisplayName = "没有可调用的工具时也释放已建立的连接")]
    public async Task PrepareReleasesConnectionOnError()
    {
        FakeSession session = new(Tools());
        FakeConnector connector = new(session);
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [Definition("mcp/files/read")],
            Working(), TestContext.Current.CancellationToken);

        prepared.AssertErrorCode(ErrorCodes.ToolDuplicate);
        Assert.Equal(1, session.DisposeCount);
    }

    [Fact(DisplayName = "调用名冲突时给出冲突错误")]
    public async Task PrepareRejectsCallNameConflicts()
    {
        FakeConnector connector = new(new FakeSession(Tools()));
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files")],
            [Definition("mcp_files_read")],
            Working(), TestContext.Current.CancellationToken);

        prepared.AssertErrorCode(ErrorCodes.ToolCallName);
    }

    [Fact(DisplayName = "服务端工具名不合法时拒绝发现")]
    public async Task PrepareRejectsIllegalToolNames()
    {
        FakeConnector connector = new(new FakeSession([new McpToolDescriptor("bad name", "x", Schema(), null)]));
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files")],
            [],
            Working(), TestContext.Current.CancellationToken);

        prepared.AssertErrorCode(ErrorCodes.ToolInvalid);
    }

    [Fact(DisplayName = "连接失败时返回错误且不残留会话")]
    public async Task PrepareReportsConnectFailure()
    {
        FakeConnector connector = new(new FakeSession(Tools())) { ConnectError = new IOException("连不上") };
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files")],
            [],
            Working(), TestContext.Current.CancellationToken);

        prepared.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Contains("连不上", prepared.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "工具发现失败时释放已建立的连接")]
    public async Task PrepareReleasesConnectionOnDiscoveryFailure()
    {
        FakeSession session = new(Tools()) { ListError = new IOException("列表失败") };
        FakeConnector connector = new(session);
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/files")],
            [],
            Working(), TestContext.Current.CancellationToken);

        prepared.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Equal(1, session.DisposeCount);
    }

    [Fact(DisplayName = "每次准备都重新连接并列工具，不跨准备缓存")]
    public async Task PrepareDoesNotCacheBetweenCalls()
    {
        FakeConnector connector = new(new FakeSession(Tools()));
        McpToolProvider provider = new([Files], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> first = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken);
        ErrorOr<McpToolPreparation> second = await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken);

        Assert.False(first.IsError);
        Assert.False(second.IsError);
        Assert.Equal(2, connector.Connected);
        Assert.Equal(2, connector.Session.ListCount);
    }

    [Fact(DisplayName = "调用成功时把内容块与结构化内容包装为工具 data")]
    public async Task InvokeMapsCallResultToToolPayload()
    {
        FakeSession session = new(Tools())
        {
            Result = new McpCallResult(
                [JsonDocument.Parse("""{"type":"text","text":"hi"}""").RootElement.Clone()],
                JsonDocument.Parse("""{"a":1}""").RootElement.Clone(),
                false),
        };
        McpToolProvider provider = new([Files], new FakeConnector(session), TestTime.Clock());
        McpToolPreparation prepared = (await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken)).Value;
        ToolFunction function = Assert.Single(prepared.Functions);

        ErrorOr<ToolPayload> result = await function.InvokeAsync(
            new ToolCallArguments(new Dictionary<string, object?> { ["path"] = "a", ["nil"] = null }),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        JsonElement data = result.Value.Data;
        Assert.Equal("text", data.GetProperty("content")[0].GetProperty("type").GetString());
        Assert.Equal("hi", data.GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Equal(1, data.GetProperty("structuredContent").GetProperty("a").GetInt32());
        Assert.Equal("read", session.LastName);
        Assert.True(session.LastArguments.ContainsKey("path"));
        Assert.False(session.LastArguments.ContainsKey("nil"));
    }

    [Fact(DisplayName = "服务端标记错误时转换为工具执行错误并带出文字说明")]
    public async Task InvokeMapsServerErrorToExecuteError()
    {
        FakeSession session = new(Tools())
        {
            Result = new McpCallResult(
                [JsonDocument.Parse("""{"type":"text","text":"文件不存在"}""").RootElement.Clone()],
                null,
                true),
        };
        McpToolProvider provider = new([Files], new FakeConnector(session), TestTime.Clock());
        McpToolPreparation prepared = (await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken)).Value;

        ErrorOr<ToolPayload> result = await Assert.Single(prepared.Functions).InvokeAsync(
            new ToolCallArguments(new Dictionary<string, object?>()),
            TestContext.Current.CancellationToken);

        result.AssertErrorCode(ToolErrorCodes.Execute);
        Assert.Equal("文件不存在", result.FirstError.Description);
    }

    [Fact(DisplayName = "调用异常转换为工具执行错误，调用取消向上传播")]
    public async Task InvokeMapsExceptionAndPropagatesCancellation()
    {
        FakeSession session = new(Tools()) { CallError = new InvalidOperationException("断了") };
        McpToolProvider provider = new([Files], new FakeConnector(session), TestTime.Clock());
        McpToolPreparation prepared = (await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken)).Value;
        ToolFunction function = Assert.Single(prepared.Functions);
        ToolCallArguments arguments = new(new Dictionary<string, object?>());

        ErrorOr<ToolPayload> failed = await function.InvokeAsync(arguments, TestContext.Current.CancellationToken);
        failed.AssertErrorCode(ToolErrorCodes.Execute);
        Assert.Contains("断了", failed.FirstError.Description, StringComparison.Ordinal);

        using CancellationTokenSource canceled = new();
        canceled.Cancel();
        session.CallError = new OperationCanceledException(canceled.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await function.InvokeAsync(arguments, canceled.Token));
    }

    [Fact(DisplayName = "多个服务同时命中时按白名单宽窄只连接命中服务的事件")]
    public async Task PrepareConnectsOnlyServersMentionedInWhitelist()
    {
        McpServerDefinition other = new("other", McpTransportKind.Stdio);
        FakeSession filesSession = new([new McpToolDescriptor("read", "读", Schema(), null)]);
        FakeSession otherSession = new([new McpToolDescriptor("run", "跑", Schema(), null)]);
        RecordingConnector connector = new(filesSession, otherSession);
        McpToolProvider provider = new([Files, other], connector, TestTime.Clock());

        ErrorOr<McpToolPreparation> prepared = await provider.PrepareAsync(
            [new ToolPath("mcp/other")],
            [],
            Working(), TestContext.Current.CancellationToken);

        Assert.False(prepared.IsError);
        Assert.Equal(["other"], connector.ConnectedNames);
        Assert.Equal("mcp/other/run", Assert.Single(prepared.Value.Definitions).Path.Value);
        Assert.Equal(0, filesSession.DisposeCount);
        await prepared.Value.DisposeAsync();
        Assert.Equal(1, otherSession.DisposeCount);
    }

    [Fact(DisplayName = "准备结果重复释放只释放一次")]
    public async Task DisposalIsIdempotent()
    {
        FakeSession session = new(Tools());
        McpToolProvider provider = new([Files], new FakeConnector(session), TestTime.Clock());
        McpToolPreparation prepared = (await provider.PrepareAsync(
            [new ToolPath("mcp/files/read")],
            [],
            Working(), TestContext.Current.CancellationToken)).Value;

        await prepared.DisposeAsync();
        await prepared.DisposeAsync();

        Assert.Equal(1, session.DisposeCount);
    }

    private static IReadOnlyList<McpToolDescriptor> Tools() =>
    [
        new McpToolDescriptor("read", "读文件", Schema(), null),
        new McpToolDescriptor("write", null, Schema(), null),
    ];

    private static JsonElement Schema() =>
        JsonDocument.Parse("""{"type":"object","properties":{"path":{"type":"string"}}}""").RootElement.Clone();

    private static ToolDefinition Definition(string path) =>
        new(new ToolPath(path), "静态", ToolInputSchema.Empty)
        {
            ReturnSchema = ToolReturnSchema.Empty,
        };

    private sealed class RecordingConnector(params (FakeSession Session, string Name)[] sessions) : IMcpServerConnector
    {
        public RecordingConnector(FakeSession first, FakeSession second)
            : this((first, "files"), (second, "other"))
        {
        }

        public List<string> ConnectedNames { get; } = [];

        public Task<IMcpToolSession> ConnectAsync(McpServerDefinition server, CancellationToken cancellationToken)
        {
            ConnectedNames.Add(server.Name);

            return Task.FromResult<IMcpToolSession>(
                sessions.Single(entry => entry.Name == server.Name).Session);
        }
    }

    private sealed class FakeConnector(FakeSession session) : IMcpServerConnector
    {
        public int Connected { get; private set; }

        public FakeSession Session { get; } = session;

        public Exception? ConnectError { get; init; }

        public Task<IMcpToolSession> ConnectAsync(McpServerDefinition server, CancellationToken cancellationToken)
        {
            Connected++;
            if (ConnectError is { } error)
            {
                throw error;
            }

            return Task.FromResult<IMcpToolSession>(Session);
        }
    }

    private sealed class FakeSession(IReadOnlyList<McpToolDescriptor> tools) : IMcpToolSession
    {
        public int ListCount { get; private set; }

        public int DisposeCount { get; private set; }

        public Exception? ListError { get; init; }

        public Exception? CallError { get; set; }

        public McpCallResult Result { get; init; } = new([], null, false);

        public string? LastName { get; private set; }

        public IReadOnlyDictionary<string, object?> LastArguments { get; private set; } = new Dictionary<string, object?>();

        public ValueTask<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(CancellationToken cancellationToken)
        {
            ListCount++;
            if (ListError is { } error)
            {
                throw error;
            }

            return ValueTask.FromResult(tools);
        }

        public ValueTask<McpCallResult> CallToolAsync(
            string name,
            IReadOnlyDictionary<string, object?> arguments,
            CancellationToken cancellationToken)
        {
            LastName = name;
            LastArguments = arguments;
            if (CallError is { } error)
            {
                throw error;
            }

            return ValueTask.FromResult(Result);
        }

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            return ValueTask.CompletedTask;
        }
    }
}
