using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Transport.Contract;
using Kuroe.Transport.Http.Protocol;
using Xunit;

namespace Kuroe.Transport.Http.Client.Tests;

/// <summary>网络客户端：握手版本校验、事件翻译、序号断档与倒退重同步、连接失败状态与能力调用。</summary>
public sealed class KuroeNetworkClientTests
{
    [Fact(DisplayName = "握手成功返回启动结果并建立连接")]
    public async Task ConnectReturnsStartup()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary("模型", 1, 2, 3, 4),
            [],
            []);
        await using KuroeNetworkClientSession client = new(transport);

        ErrorOr<ClientStartup> startup = await client.ConnectAsync(TestContext.Current.CancellationToken);

        Assert.False(startup.IsError);
        Assert.Equal("模型", startup.Value.Summary.Model);
        Assert.Equal(DateTimeOffset.UnixEpoch, startup.Value.ServerTime);
        Assert.Equal(ClientConnectionState.Connected, client.Connection);
    }

    [Fact(DisplayName = "握手版本不匹配返回协议错误并保持未连接")]
    public async Task ConnectRejectsMismatchedVersion()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            "999",
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        await using KuroeNetworkClientSession client = new(transport);
        List<ClientConnectionChange> changes = [];
        client.ConnectionChanged += changes.Add;

        ErrorOr<ClientStartup> startup = await client.ConnectAsync(TestContext.Current.CancellationToken);

        Assert.True(startup.IsError);
        Assert.Equal(ProtocolErrorCodes.Version, Assert.Single(startup.Errors).Code);
        Assert.Equal(ClientConnectionState.Disconnected, client.Connection);
        Assert.False(transport.EventsOpened);
        Assert.DoesNotContain(changes, change => change.State == ClientConnectionState.Connected);
    }

    [Fact(DisplayName = "序号跳跃触发重同步且事件被翻译")]
    public async Task SequenceGapRequestsResync()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        await using KuroeNetworkClientSession client = new(transport);
        int resyncs = 0;
        client.ResyncRequired += () => Interlocked.Increment(ref resyncs);
        List<ExecutionNotice> notices = [];
        client.NoticeReceived += notices.Add;
        await client.ConnectAsync(TestContext.Current.CancellationToken);
        transport.Enqueue(new TransportEvent("notice", "{\"level\":\"Warning\",\"text\":\"提醒\"}", 1));
        transport.Enqueue(new TransportEvent("notice", "{\"level\":\"Information\",\"text\":\"后条\"}", 3));

        await transport.ExpectAsync(2);

        Assert.Equal(["提醒", "后条"], notices.Select(notice => notice.Text));
        Assert.True(Volatile.Read(ref resyncs) > 0);
    }

    [Fact(DisplayName = "序号倒退或重复触发重同步")]
    public async Task SequenceBackwardRequestsResync()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        await using KuroeNetworkClientSession client = new(transport);
        int resyncs = 0;
        client.ResyncRequired += () => Interlocked.Increment(ref resyncs);
        await client.ConnectAsync(TestContext.Current.CancellationToken);
        transport.Enqueue(new TransportEvent("notice", "{\"level\":\"Information\",\"text\":\"一\"}", 3));
        transport.Enqueue(new TransportEvent("notice", "{\"level\":\"Information\",\"text\":\"二\"}", 3));

        await transport.ExpectAsync(2);

        Assert.Equal(1, Volatile.Read(ref resyncs));
    }

    [Fact(DisplayName = "新连接的就绪事件让序号从一重新起算且不触发重同步")]
    public async Task ReadyEventRestartsSequenceWithoutResync()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        await using KuroeNetworkClientSession client = new(transport);
        int resyncs = 0;
        client.ResyncRequired += () => Interlocked.Increment(ref resyncs);
        await client.ConnectAsync(TestContext.Current.CancellationToken);
        transport.Enqueue(new TransportEvent("notice", "{\"level\":\"Information\",\"text\":\"旧\"}", 4));
        transport.Enqueue(new TransportEvent("ready", "{}", 1));
        transport.Enqueue(new TransportEvent("notice", "{\"level\":\"Information\",\"text\":\"新\"}", 2));

        await transport.ExpectAsync(3);

        Assert.Equal(0, Volatile.Read(ref resyncs));
    }

    [Fact(DisplayName = "事件流打开失败转为重连状态并请求重同步")]
    public async Task EventFeedFailureMarksReconnectingAndResyncs()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        transport.OpenEvents = () => [Error.Failure(TransportErrorCodes.Stream, "事件流不可用。")];
        await using KuroeNetworkClientSession client = new(transport);
        TaskCompletionSource resynced = new(TaskCreationOptions.RunContinuationsAsynchronously);
        client.ResyncRequired += () => resynced.TrySetResult();
        await client.ConnectAsync(TestContext.Current.CancellationToken);

        await resynced.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ClientConnectionState.Reconnecting, client.Connection);
    }

    [Fact(DisplayName = "按短键取任务时经任务列表匹配唯一任务")]
    public async Task FindByReferenceResolvesUniqueShortKey()
    {
        TaskSummary first = new(
            new TaskId(1), "第一个", "默认", TaskState.Running, 0, 0, 1, 0,
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        transport.Replies[ProtocolOperations.Tasks] = TransportJson.TaskList([first]);
        transport.Replies[ProtocolOperations.Task(first.Id.Value)] = TransportJson.Task(
            Snapshot(first.Id));
        await using KuroeNetworkClientSession client = new(transport);
        await client.ConnectAsync(TestContext.Current.CancellationToken);

        ErrorOr<TaskSnapshot> found = await client.Tasks.FindByReferenceAsync(
            first.Id.DisplayKey,
            TestContext.Current.CancellationToken);
        ErrorOr<TaskSnapshot> missing = await client.Tasks.FindByReferenceAsync(
            "ffffffff",
            TestContext.Current.CancellationToken);

        Assert.False(found.IsError);
        Assert.Equal(first.Id, found.Value.Id);
        Assert.True(missing.IsError);
        Assert.Equal(FlowErrorCodes.TaskNotFound, Assert.Single(missing.Errors).Code);
    }

    [Fact(DisplayName = "内容上传文件名不合法时返回错误且不发出请求")]
    public async Task ImportContentRejectsUnsafeFileName()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        await using KuroeNetworkClientSession client = new(transport);
        await client.ConnectAsync(TestContext.Current.CancellationToken);

        ErrorOr<FlowImportView> flow = await client.Flows.ImportContentAsync(
            "..\\evil.flow.json",
            [1],
            TestContext.Current.CancellationToken);
        ErrorOr<CatalogImportView> catalog = await client.Catalog.ImportContentAsync(
            string.Empty,
            [1],
            TestContext.Current.CancellationToken);

        Assert.True(flow.IsError);
        Assert.Equal(FlowErrorCodes.RequestInvalid, Assert.Single(flow.Errors).Code);
        Assert.True(catalog.IsError);
        Assert.Equal(FlowErrorCodes.RequestInvalid, Assert.Single(catalog.Errors).Code);
        Assert.Equal(ProtocolOperations.Handshake, transport.LastOperation);
    }

    [Fact(DisplayName = "内容上传请求携带转义后的原文件名")]
    public async Task ImportContentSendsEscapedFileName()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        transport.Replies[ProtocolOperations.ImportFlowContent("示例 1.flow.json")] = TransportJson.Imported(
            new FlowImportView("目标", 1, 2, []));
        await using KuroeNetworkClientSession client = new(transport);
        await client.ConnectAsync(TestContext.Current.CancellationToken);

        ErrorOr<FlowImportView> imported = await client.Flows.ImportContentAsync(
            "示例 1.flow.json",
            [1, 2],
            TestContext.Current.CancellationToken);

        Assert.False(imported.IsError);
        Assert.Equal(ProtocolOperations.ImportFlowContent("示例 1.flow.json"), transport.LastOperation);
        Assert.Equal(1, imported.Value.Flows);
    }

    [Fact(DisplayName = "设置写入值按字符串发送，不按 JSON 字面量改写")]
    public async Task SettingValueIsSentAsAString()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        transport.Replies[ProtocolOperations.SetSetting] = TransportJson.Effect(ChangeEffectView.None);
        await using KuroeNetworkClientSession client = new(transport);
        await client.ConnectAsync(TestContext.Current.CancellationToken);

        await client.Settings.ChangeAsync("Runtime:LogLevel", "true", TestContext.Current.CancellationToken);
        using System.Text.Json.JsonDocument boolean = System.Text.Json.JsonDocument.Parse(transport.LastBody!);
        Assert.Equal(System.Text.Json.JsonValueKind.String, boolean.RootElement.GetProperty("value").ValueKind);
        Assert.Equal("true", boolean.RootElement.GetProperty("value").GetString());

        await client.Settings.ChangeAsync("Runtime:LogLevel", "null", TestContext.Current.CancellationToken);
        using System.Text.Json.JsonDocument nullValue = System.Text.Json.JsonDocument.Parse(transport.LastBody!);
        Assert.Equal(System.Text.Json.JsonValueKind.String, nullValue.RootElement.GetProperty("value").ValueKind);
        Assert.Equal("null", nullValue.RootElement.GetProperty("value").GetString());
    }

    [Fact(DisplayName = "目录内容导入不暴露服务端临时路径")]
    public async Task CatalogContentImportReturnsOriginalFileName()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        transport.Replies[ProtocolOperations.ImportCatalogContent("目录.json")] = TransportJson.CatalogImported(
            new CatalogImportView("/tmp/kuroe-temp/目录.json", [], []));
        await using KuroeNetworkClientSession client = new(transport);
        await client.ConnectAsync(TestContext.Current.CancellationToken);

        ErrorOr<CatalogImportView> imported = await client.Catalog.ImportContentAsync(
            "目录.json",
            [1],
            TestContext.Current.CancellationToken);

        Assert.False(imported.IsError);
        Assert.Equal("目录.json", imported.Value.Source);
    }

    [Fact(DisplayName = "导出写入本地失败返回文件错误")]
    public async Task ExportTargetWriteFailureReturnsFileError()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        transport.Replies[ProtocolOperations.DownloadCatalog] = string.Empty;
        await using KuroeNetworkClientSession client = new(transport);
        await client.ConnectAsync(TestContext.Current.CancellationToken);

        ErrorOr<string> exported = await client.Catalog.ExportAsync(
            Path.GetTempPath(),
            TestContext.Current.CancellationToken);

        Assert.True(exported.IsError);
        Assert.Equal(FlowErrorCodes.FlowWrite, Assert.Single(exported.Errors).Code);
    }

    [Fact(DisplayName = "工具可选前缀经协议读取")]
    public async Task ToolPrefixesAreRead()
    {
        FakeTransport transport = new();
        transport.Replies[ProtocolOperations.Handshake] = TransportJson.Handshake(
            ProtocolOperations.Version,
            DateTimeOffset.UnixEpoch,
            new StartupSummary(null, 0, 0, 0, 0),
            [],
            []);
        transport.Replies[ProtocolOperations.ToolPrefixes] = TransportJson.ToolPrefixes(["mcp/files", "mcp/remote"]);
        await using KuroeNetworkClientSession client = new(transport);
        await client.ConnectAsync(TestContext.Current.CancellationToken);

        ErrorOr<IReadOnlyList<string>> prefixes = await client.Tools.PrefixesAsync(
            TestContext.Current.CancellationToken);

        Assert.False(prefixes.IsError);
        Assert.Equal(["mcp/files", "mcp/remote"], prefixes.Value);
    }

    private static TaskSnapshot Snapshot(TaskId id) =>
        new(
            id,
            "第一个",
            new StartInputs([]),
            new FlowView("默认", "graph", null, [], [], [], new FlowImplementation("graph")),
            TaskState.Running,
            0,
            [],
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);

    private sealed class FakeTransport : ITransport
    {
        private readonly System.Threading.Channels.Channel<TransportEvent> _events =
            System.Threading.Channels.Channel.CreateUnbounded<TransportEvent>();
        private int _yielded;
        private int _expected = -1;
        private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _opened;

        public Dictionary<string, string> Replies { get; } = new(StringComparer.Ordinal);

        /// <summary>事件流打开方式，没有给出即交出按队列逐条读出的事件流。</summary>
        public Func<ErrorOr<ITransportEventFeed>>? OpenEvents { get; set; }

        /// <summary>事件流是否已打开。</summary>
        public bool EventsOpened => _opened;

        /// <summary>最近一次请求的操作名。</summary>
        public string? LastOperation { get; private set; }

        /// <summary>最近一次请求的正文。</summary>
        public string? LastBody { get; private set; }

        /// <summary>等到事件流交出给定条数的事件。</summary>
        public Task ExpectAsync(int count)
        {
            lock (_events)
            {
                _expected = count;
                if (_yielded >= count)
                {
                    _reached.TrySetResult();
                }

                return _reached.Task.WaitAsync(TestContext.Current.CancellationToken);
            }
        }

        public void Enqueue(TransportEvent item) => _events.Writer.TryWrite(item);

        public TransportConnectionState Connection => TransportConnectionState.Connected;

        public event Action<TransportConnectionChange>? ConnectionChanged
        {
            add { }
            remove { }
        }

        public Task<ErrorOr<TransportReply>> SendAsync(
            TransportRequest request,
            CancellationToken cancellationToken = default)
        {
            LastOperation = request.Operation;
            LastBody = request.Body;

            return Task.FromResult<ErrorOr<TransportReply>>(
                Replies.TryGetValue(request.Operation, out string? body)
                    ? new TransportReply(true, body)
                    : new TransportReply(false, TransportJson.Error([Error.NotFound("Stub.Missing", "没有操作。")])));
        }

        public Task<ErrorOr<ITransportEventFeed>> OpenEventsAsync(CancellationToken cancellationToken = default)
        {
            _opened = true;

            return Task.FromResult(OpenEvents is { } open ? open() : (ErrorOr<ITransportEventFeed>)new Feed(_events.Reader, OnYielded));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private void OnYielded()
        {
            lock (_events)
            {
                _yielded++;
                if (_expected >= 0 && _yielded >= _expected)
                {
                    _reached.TrySetResult();
                }
            }
        }

        private sealed class Feed(
            System.Threading.Channels.ChannelReader<TransportEvent> reader,
            Action yielded) : ITransportEventFeed
        {
            public async IAsyncEnumerable<TransportEvent> ReadAsync(
                [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
            {
                await foreach (TransportEvent item in reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
                {
                    yield return item;
                    yielded();
                }
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
