using ErrorOr;
using Kuroe.Application.Model;
using Kuroe.Transport.Client.Contract;

namespace Kuroe.Presentation.Tests;

/// <summary>测试用客户端会话包装：只替换用例点名的端口，其余成员原样交回被包装的会话，事件与生命周期也经它转发。</summary>
internal sealed class PartialClientSession(IClientSession inner) : IClientSession
{
    /// <summary>替换的任务查询端口，没有给出时用被包装会话的端口。</summary>
    public IClientTasks? TasksPort { get; init; }

    /// <summary>替换的任务动作端口。</summary>
    public IClientTaskActions? ActionsPort { get; init; }

    /// <summary>替换的交付端口。</summary>
    public IClientPendingDelivery? DeliveryPort { get; init; }

    /// <summary>替换的会话端口。</summary>
    public IClientDialogue? DialoguePort { get; init; }

    /// <summary>替换的流程端口。</summary>
    public IClientFlows? FlowsPort { get; init; }

    /// <summary>替换的目录端口。</summary>
    public IClientCatalog? CatalogPort { get; init; }

    /// <summary>替换的设置端口。</summary>
    public IClientSettings? SettingsPort { get; init; }

    /// <summary>替换的工具端口。</summary>
    public IClientTools? ToolsPort { get; init; }

    /// <inheritdoc/>
    public IClientTasks Tasks => TasksPort ?? inner.Tasks;

    /// <inheritdoc/>
    public IClientTaskActions Actions => ActionsPort ?? inner.Actions;

    /// <inheritdoc/>
    public IClientPendingDelivery Delivery => DeliveryPort ?? inner.Delivery;

    /// <inheritdoc/>
    public IClientDialogue Dialogue => DialoguePort ?? inner.Dialogue;

    /// <inheritdoc/>
    public IClientFlows Flows => FlowsPort ?? inner.Flows;

    /// <inheritdoc/>
    public IClientCatalog Catalog => CatalogPort ?? inner.Catalog;

    /// <inheritdoc/>
    public IClientSettings Settings => SettingsPort ?? inner.Settings;

    /// <inheritdoc/>
    public IClientTools Tools => ToolsPort ?? inner.Tools;

    /// <inheritdoc/>
    public StartupSummary Summary => inner.Summary;

    /// <inheritdoc/>
    public DateTimeOffset Now => inner.Now;

    /// <inheritdoc/>
    public ClientConnectionState Connection => inner.Connection;

    /// <inheritdoc/>
    public event Action<ClientConnectionChange>? ConnectionChanged
    {
        add => inner.ConnectionChanged += value;
        remove => inner.ConnectionChanged -= value;
    }

    /// <inheritdoc/>
    public event Action? ResyncRequired
    {
        add => inner.ResyncRequired += value;
        remove => inner.ResyncRequired -= value;
    }

    /// <inheritdoc/>
    public event Action<ExecutionNotice>? NoticeReceived
    {
        add => inner.NoticeReceived += value;
        remove => inner.NoticeReceived -= value;
    }

    /// <inheritdoc/>
    public event Action<TaskId>? TaskChanged
    {
        add => inner.TaskChanged += value;
        remove => inner.TaskChanged -= value;
    }

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged
    {
        add => inner.StreamChanged += value;
        remove => inner.StreamChanged -= value;
    }

    /// <inheritdoc/>
    public event Action<DialogueTurnArrival>? TurnCompleted
    {
        add => inner.TurnCompleted += value;
        remove => inner.TurnCompleted -= value;
    }

    /// <inheritdoc/>
    public Task<ErrorOr<ClientStartup>> ConnectAsync(CancellationToken cancellationToken = default) =>
        inner.ConnectAsync(cancellationToken);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => inner.DisposeAsync();
}

/// <summary>返回错误的客户端端口替身：每个操作的错误由用例给出，没有给出即返回简单默认值。</summary>
internal sealed class FailingClientPorts
{
    /// <summary>目录读取返回的错误，没有给出即交出一份空目录。</summary>
    public IReadOnlyList<Error>? CatalogReadErrors { get; init; }

    /// <summary>流程列表返回的错误，没有给出即交出空流程库。</summary>
    public IReadOnlyList<Error>? FlowsErrors { get; init; }

    /// <summary>工具列表返回的错误，没有给出即交出空工具表。</summary>
    public IReadOnlyList<Error>? ToolsErrors { get; init; }

    /// <summary>任务概要返回的错误，没有给出即交出空任务表。</summary>
    public IReadOnlyList<Error>? TasksErrors { get; init; }

    /// <summary>会话列表读取返回的错误。</summary>
    public IReadOnlyList<Error>? DialogueAllErrors { get; init; }

    /// <summary>当前会话读取返回的错误。</summary>
    public IReadOnlyList<Error>? DialogueActiveErrors { get; init; }

    /// <summary>模式列表读取返回的错误。</summary>
    public IReadOnlyList<Error>? DialogueModesErrors { get; init; }

    /// <summary>会话端口替身。</summary>
    public FailingClientDialogue Dialogue => new()
    {
        AllErrors = DialogueAllErrors,
        ActiveErrors = DialogueActiveErrors,
        ModesErrors = DialogueModesErrors,
    };

    /// <summary>目录端口替身。</summary>
    public IClientCatalog Catalog => new CatalogViewPort(CatalogReadErrors);

    /// <summary>流程端口替身。</summary>
    public IClientFlows Flows => new FlowsPort(FlowsErrors);

    /// <summary>工具端口替身。</summary>
    public IClientTools Tools => new ToolsPort(ToolsErrors);

    /// <summary>任务查询端口替身。</summary>
    public IClientTasks Tasks => new TasksPort(TasksErrors);

    private sealed class CatalogViewPort(IReadOnlyList<Error>? errors) : IClientCatalog
    {
        public Task<ErrorOr<CatalogView>> ReadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(errors is { Count: > 0 }
                ? (ErrorOr<CatalogView>)[.. errors]
                : new CatalogView([], [], null));

        public Task<ErrorOr<Success>> AddProviderAsync(string name, string endpoint, string credential, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<Success>> SetProviderKeyAsync(string provider, string credential, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<Success>> RemoveProviderAsync(string provider, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<Success>> AddModelAsync(string model, string provider, string providerModel, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<ModelSelectionView>> SelectModelAsync(string model, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<ModelSelectionView>> UnselectModelAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<ModelRemovalView>> RemoveModelAsync(string model, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<string>> ExportAsync(string target, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<byte[]>> ExportContentAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<CatalogImportView>> ImportAsync(string source, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<CatalogImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FlowsPort(IReadOnlyList<Error>? errors) : IClientFlows
    {
        public Task<ErrorOr<IReadOnlyList<FlowTemplateView>>> AllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(errors is { Count: > 0 }
                ? (ErrorOr<IReadOnlyList<FlowTemplateView>>)[.. errors]
                : new List<FlowTemplateView>());

        public Task<ErrorOr<Success>> ReloadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(errors is { Count: > 0 } ? (ErrorOr<Success>)[.. errors] : (ErrorOr<Success>)Result.Success);

        public Task<ErrorOr<FlowImportView>> ImportAsync(string source, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<FlowImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class ToolsPort(IReadOnlyList<Error>? errors) : IClientTools
    {
        public Task<ErrorOr<IReadOnlyList<ToolCatalogEntry>>> AllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(errors is { Count: > 0 }
                ? (ErrorOr<IReadOnlyList<ToolCatalogEntry>>)[.. errors]
                : new List<ToolCatalogEntry>());

        public Task<ErrorOr<IReadOnlyList<string>>> PrefixesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(errors is { Count: > 0 }
                ? (ErrorOr<IReadOnlyList<string>>)[.. errors]
                : new List<string>());
    }

    private sealed class TasksPort(IReadOnlyList<Error>? errors) : IClientTasks
    {
        public Task<ErrorOr<IReadOnlyList<TaskSummary>>> SummariesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(errors is { Count: > 0 }
                ? (ErrorOr<IReadOnlyList<TaskSummary>>)[.. errors]
                : new List<TaskSummary>());

        public Task<ErrorOr<TaskSnapshot>> FindAsync(TaskId id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<TaskSnapshot>> FindByReferenceAsync(string reference, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ErrorOr<IReadOnlyList<ExecutionSnapshot>>> LiveExecutionsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}

/// <summary>会话端口替身：每个操作按用例给出的错误返回，没有给出即交出空会话、空模式或动作成立。</summary>
internal sealed class FailingClientDialogue : IClientDialogue
{
    /// <summary>当前会话读取返回的错误。</summary>
    public IReadOnlyList<Error>? ActiveErrors { get; set; }

    /// <summary>会话列表读取返回的错误。</summary>
    public IReadOnlyList<Error>? AllErrors { get; set; }

    /// <summary>模式列表读取返回的错误。</summary>
    public IReadOnlyList<Error>? ModesErrors { get; set; }

    /// <summary>当前会话，没有给出即没有当前会话。</summary>
    public SessionView? Active { get; set; }

    /// <summary>全部会话。</summary>
    public IReadOnlyList<SessionView> Sessions { get; set; } = [];

    /// <summary>删除时收到的会话号，没有调用时为空。</summary>
    public TaskId? Deleted { get; private set; }

    /// <inheritdoc/>
    public Task<ErrorOr<SessionView?>> ActiveAsync(CancellationToken cancellationToken = default)
    {
        if (ActiveErrors is { Count: > 0 } errors)
        {
            return Task.FromResult<ErrorOr<SessionView?>>([.. errors]);
        }

        return Task.FromResult<ErrorOr<SessionView?>>(Active);
    }

    /// <inheritdoc/>
    public Task<ErrorOr<IReadOnlyList<SessionView>>> AllAsync(CancellationToken cancellationToken = default)
    {
        if (AllErrors is { Count: > 0 } errors)
        {
            return Task.FromResult<ErrorOr<IReadOnlyList<SessionView>>>([.. errors]);
        }

        return Task.FromResult(Ok(Sessions));
    }

    /// <inheritdoc/>
    public Task<ErrorOr<IReadOnlyList<SessionModeView>>> ModesAsync(CancellationToken cancellationToken = default)
    {
        if (ModesErrors is { Count: > 0 } errors)
        {
            return Task.FromResult<ErrorOr<IReadOnlyList<SessionModeView>>>([.. errors]);
        }

        IReadOnlyList<SessionModeView> modes = [new("read", "只读"), new("edit", "更改")];

        return Task.FromResult(Ok(modes));
    }

    private static ErrorOr<T> Ok<T>(T value) => value;

    /// <inheritdoc/>
    public Task<ErrorOr<SessionView>> CreateAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<ErrorOr<SessionView>>(new SessionView(
            new TaskId(1),
            "新对话",
            "示例模型",
            "zh-CN",
            "read",
            "只读",
            "GetLocalTime\nKuroeInfo\nfile/read\nsource\ngit/read\ndotnet/read",
            TaskState.Running,
            false,
            0,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch));

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> SwitchSessionAsync(TaskId id, CancellationToken cancellationToken = default) =>
        Task.FromResult<ErrorOr<Success>>(Result.Success);

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> ChangeModeAsync(TaskId id, string modeKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<ErrorOr<Success>>(Result.Success);

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> ChangeToolsAsync(TaskId id, string tools, CancellationToken cancellationToken = default) =>
        Task.FromResult<ErrorOr<Success>>(Result.Success);

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> RenameAsync(TaskId id, string title, CancellationToken cancellationToken = default) =>
        Task.FromResult<ErrorOr<Success>>(Result.Success);

    /// <inheritdoc/>
    public Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id, CancellationToken cancellationToken = default) =>
        Task.FromResult<ErrorOr<DialogueHistoryView>>(new DialogueHistoryView([], [], []));

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> SendAsync(TaskId id, string input, CancellationToken cancellationToken = default) =>
        Task.FromResult<ErrorOr<Success>>(Result.Success);

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> DeleteAsync(TaskId id, CancellationToken cancellationToken = default)
    {
        Deleted = id;

        return Task.FromResult<ErrorOr<Success>>(Result.Success);
    }
}


/// <summary>按用例给出的错误装出一个客户端会话：只覆盖有错误的端口，其余用替身。</summary>
internal static class FailingClient
{
    /// <summary>按端口错误装配客户端会话。</summary>
    /// <param name="ports">各端口的错误设置。</param>
    public static IClientSession Of(FailingClientPorts ports) =>
        new PartialClientSession(TestClient.Of())
        {
            DialoguePort = ports.Dialogue,
            CatalogPort = ports.Catalog,
            FlowsPort = ports.Flows,
            ToolsPort = ports.Tools,
            TasksPort = ports.Tasks,
        };
}
