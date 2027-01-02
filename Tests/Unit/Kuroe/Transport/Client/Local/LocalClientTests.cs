using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Xunit;

namespace Kuroe.Transport.Client.Local.Tests;

/// <summary>本地客户端会话：连接恢复、设置可编辑标记与事件转发。</summary>
public sealed class LocalClientTests
{
    [Fact(DisplayName = "本地客户端连接触发恢复并返回启动结果")]
    public async Task ConnectRestoresAndReturnsStartup()
    {
        StubSession session = new();
        await using LocalKuroeClientSession client = new(session, [Error.Validation("Stub.Warning", "提示。")]);

        ErrorOr<ClientStartup> startup = await client.ConnectAsync(TestContext.Current.CancellationToken);

        Assert.False(startup.IsError);
        Assert.True(session.Restored);
        Assert.Equal("示例模型", startup.Value.Summary.Model);
        Assert.Single(startup.Value.Warnings);
        Assert.Equal(ClientConnectionState.Serverless, client.Connection);
    }

    [Fact(DisplayName = "内容导入拒绝带路径成分的文件名且不调用端口")]
    public async Task ImportContentRejectsUnsafeFileName()
    {
        StubSession session = new();
        await using LocalKuroeClientSession client = new(session, []);

        ErrorOr<FlowImportView> flow = await client.Flows.ImportContentAsync(
            "../evil.flow.json",
            [1, 2, 3],
            TestContext.Current.CancellationToken);
        ErrorOr<CatalogImportView> catalog = await client.Catalog.ImportContentAsync(
            "子目录/catalog.json",
            [1, 2, 3],
            TestContext.Current.CancellationToken);

        Assert.True(flow.IsError);
        Assert.Equal(FlowErrorCodes.RequestInvalid, Assert.Single(flow.Errors).Code);
        Assert.True(catalog.IsError);
        Assert.Equal(FlowErrorCodes.RequestInvalid, Assert.Single(catalog.Errors).Code);
        Assert.False(session.LibraryCalled);
    }

    [Fact(DisplayName = "内容导入保留原文件名与完整后缀交给端口")]
    public async Task ImportContentKeepsFullFileName()
    {
        StubSession session = new();
        await using LocalKuroeClientSession client = new(session, []);

        ErrorOr<FlowImportView> flow = await client.Flows.ImportContentAsync("示例.flow.json", [1, 2, 3], TestContext.Current.CancellationToken);
        ErrorOr<CatalogImportView> catalog = await client.Catalog.ImportContentAsync("目录.json", [4, 5], TestContext.Current.CancellationToken);

        Assert.Equal("示例.flow.json", session.LibraryFileName);
        Assert.Equal("目录.json", session.CatalogFileName);
        Assert.Equal("目录.json", catalog.Value.Source);
    }

    [Fact(DisplayName = "设置节条目带上可写标记")]
    public async Task SettingsSectionsCarryEditableFlag()
    {
        StubSession session = new()
        {
            Settings = new StubSettingsPort()
        };
        await using LocalKuroeClientSession client = new(session, []);

        ErrorOr<IReadOnlyList<SettingSectionView>> sections = await client.Settings.SectionsAsync(TestContext.Current.CancellationToken);

        Assert.False(sections.IsError);
        SettingEntryView entry = Assert.Single(Assert.Single(sections.Value).Entries);
        Assert.False(entry.Editable);
    }

    private sealed class StubSession : IKuroeSession
    {
        public bool Restored { get; private set; }

        public bool LibraryCalled { get; private set; }

        public string? LibraryFileName { get; private set; }

        public string? CatalogFileName { get; private set; }
        public IPendingDelivery Delivery => new StubDelivery();
        public ITaskActionPort Actions => new StubActions();
        public IFlowTemplates Flows => new StubFlows();
        public IFlowLibraryPort Library => new StubLibrary(path =>
        {
            LibraryCalled = true;
            LibraryFileName = Path.GetFileName(path);
        });
        public IAssistantSessions Assistant => new StubAssistant();
        public ICatalogPort Catalog => new StubCatalog(path => CatalogFileName = Path.GetFileName(path));
        public ISettingsPort Settings { get; set; } = new StubSettingsPort();
        public ITaskReader Tasks => new StubTasks();
        public IToolCatalog Tools => new StubTools();
        public StartupSummary Summary => new("示例模型", 1, 1, 1, 1);
        public DateTimeOffset Now => DateTimeOffset.UnixEpoch;
        public event Action<ExecutionNotice>? Notified { add { } remove { } }
        public event Action<DialogueTurnArrival>? TurnCompleted { add { } remove { } }
        public event Action<TaskId>? TaskChanged { add { } remove { } }
        public event Action<DialogueStreamUpdate>? StreamChanged { add { } remove { } }

        public TaskLoadReport Restore()
        {
            Restored = true;
            return new TaskLoadReport([], [], []);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StubSettingsPort : ISettingsPort
    {
        public string UserLayerFile => "用户层文件";
        public IReadOnlyList<SettingSectionView> Sections() =>
        [
            new SettingSectionView("Runtime", [new SettingEntryView("Runtime:LogLevel", "日志级别", "Debug", false)])
        ];

        public bool Editable(string path) => false;
        public bool FromUserLayer(string path) => false;
        public ErrorOr<ChangeEffectView> Change(string path, string value) => ChangeEffectView.None;
        public ErrorOr<ChangeEffectView> Clear(string path) => ChangeEffectView.None;
    }

    private sealed class StubDelivery : IPendingDelivery
    {
        public ErrorOr<Success> Answer(TaskId task, string nodePath, string answer) => Result.Success;
        public ErrorOr<Success> Approve(TaskId task) => Result.Success;
    }

    private sealed class StubActions : ITaskActionPort
    {
        public ErrorOr<TaskSnapshot> Submit(FlowTemplateView flow, StartInputs inputs) => throw new NotSupportedException();
        public ErrorOr<Success> Pause(TaskId task) => Result.Success;
        public ErrorOr<Success> ResumeTask(TaskId task) => Result.Success;
        public ErrorOr<Success> StopTask(TaskId task) => Result.Success;
        public ErrorOr<Success> Rename(TaskId task, string title) => Result.Success;
        public ErrorOr<IReadOnlyList<TaskId>> ClearSettled() => (ErrorOr<IReadOnlyList<TaskId>>)[];
        public ErrorOr<Success> StopExecution(ExecutionId execution) => Result.Success;
    }

    private sealed class StubFlows : IFlowTemplates
    {
        public IReadOnlyList<FlowTemplateView> All() => [];
    }

    private sealed class StubLibrary(Action<string>? imported = null) : IFlowLibraryPort
    {
        public ErrorOr<FlowImportView> Import(string source)
        {
            imported?.Invoke(source);

            return new FlowImportView(source, 1, 1, []);
        }

        public ErrorOr<Success> Reload() => Result.Success;
    }

    private sealed class StubAssistant : IAssistantSessions
    {
        public SessionView? Active => null;
        public IReadOnlyList<SessionView> All() => [];
        public IReadOnlyList<SessionModeView> Modes => [];
        public ErrorOr<SessionView> Create() => throw new NotSupportedException();
        public ErrorOr<Success> SwitchSession(TaskId id) => Result.Success;
        public ErrorOr<Success> ChangeMode(TaskId id, string modeKey) => Result.Success;
        public ErrorOr<Success> ChangeTools(TaskId id, string tools) => Result.Success;
        public ErrorOr<Success> Rename(TaskId id, string title) => Result.Success;
        public Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id) => Task.FromResult<ErrorOr<DialogueHistoryView>>(new DialogueHistoryView([], [], []));
        public Task<ErrorOr<Success>> Send(TaskId id, string input) => Task.FromResult<ErrorOr<Success>>(Result.Success);
        public Task<ErrorOr<Success>> DeleteAsync(TaskId id) => Task.FromResult<ErrorOr<Success>>(Result.Success);
        public event Action<DialogueStreamUpdate>? StreamChanged { add { } remove { } }
    }

    private sealed class StubCatalog(Action<string>? imported = null) : ICatalogPort
    {
        public CatalogView Read() => new([], [], null);
        public ErrorOr<Success> AddProvider(string name, string endpoint, string credential) => Result.Success;
        public ErrorOr<Success> SetProviderKey(string provider, string credential) => Result.Success;
        public ErrorOr<Success> RemoveProvider(string provider) => Result.Success;
        public ErrorOr<Success> AddModel(string model, string provider, string providerModel) => Result.Success;
        public ErrorOr<ModelSelectionView> SelectModel(string model) => throw new NotSupportedException();
        public ErrorOr<ModelSelectionView> UnselectModel() => throw new NotSupportedException();
        public ErrorOr<ModelRemovalView> RemoveModel(string model) => throw new NotSupportedException();
        public ErrorOr<string> Export(string target) => throw new NotSupportedException();
        public ErrorOr<CatalogImportView> Import(string source)
        {
            imported?.Invoke(source);

            return new CatalogImportView(source, [], []);
        }
    }

    private sealed class StubTasks : ITaskReader
    {
        public ErrorOr<TaskSnapshot> Find(TaskId id) => throw new NotSupportedException();
        public ErrorOr<TaskSnapshot> FindByReference(string reference) => throw new NotSupportedException();
        public ErrorOr<ExecutionSnapshot> FindExecution(ExecutionId id) => throw new NotSupportedException();
        public ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> FindOwnedExecution(ExecutionId id) => throw new NotSupportedException();
        public IReadOnlyList<ExecutionSnapshot> LiveExecutions() => [];
        public IReadOnlyList<TaskSnapshot> Snapshots() => [];
        public IReadOnlyList<TaskSummary> Summaries() => [];
    }

    private sealed class StubTools : IToolCatalog
    {
        public IReadOnlyList<ToolCatalogEntry> All() => [];

        public IReadOnlyList<string> Prefixes() => [];
    }
}
