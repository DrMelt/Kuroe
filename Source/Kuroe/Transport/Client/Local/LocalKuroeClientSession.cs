using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;

namespace Kuroe.Transport.Client.Local;

/// <summary>面向显示的客户端会话的本地实现：直接适配统一代码接口会话，不引入序列化与模拟网络。</summary>
public sealed class LocalKuroeClientSession : IClientSession
{
    private readonly IKuroeSession _session;
    private readonly IReadOnlyList<Error> _warnings;
    private int _connected;

    /// <summary>以代码接口会话与装配告警建立本地客户端会话。</summary>
    /// <param name="session">统一的代码接口会话，生命周期由本客户端会话持有。</param>
    /// <param name="warnings">装配阶段的不阻断告警。</param>
    public LocalKuroeClientSession(IKuroeSession session, IReadOnlyList<Error> warnings)
    {
        _session = session;
        _warnings = warnings;
        Tasks = new LocalTasks(session.Tasks);
        Actions = new LocalTaskActions(session.Actions);
        Delivery = new LocalDelivery(session.Delivery);
        Dialogue = new LocalDialogue(session.Assistant);
        Flows = new LocalFlows(session.Flows, session.Library);
        Catalog = new LocalCatalog(session.Catalog);
        Settings = new LocalSettings(session.Settings);
        Tools = new LocalTools(session.Tools);
        session.Notified += OnNotified;
        session.TaskChanged += OnTaskChanged;
        session.StreamChanged += OnStreamChanged;
        session.TurnCompleted += OnTurnCompleted;
    }

    /// <inheritdoc/>
    public IClientTasks Tasks { get; }

    /// <inheritdoc/>
    public IClientTaskActions Actions { get; }

    /// <inheritdoc/>
    public IClientPendingDelivery Delivery { get; }

    /// <inheritdoc/>
    public IClientDialogue Dialogue { get; }

    /// <inheritdoc/>
    public IClientFlows Flows { get; }

    /// <inheritdoc/>
    public IClientCatalog Catalog { get; }

    /// <inheritdoc/>
    public IClientSettings Settings { get; }

    /// <inheritdoc/>
    public IClientTools Tools { get; }

    /// <inheritdoc/>
    public StartupSummary Summary => _session.Summary;

    /// <inheritdoc/>
    public DateTimeOffset Now => _session.Now;

    /// <inheritdoc/>
    public ClientConnectionState Connection { get; private set; } = ClientConnectionState.Serverless;

    /// <inheritdoc/>
    public event Action<ClientConnectionChange>? ConnectionChanged;

    /// <inheritdoc/>
    public event Action? ResyncRequired
    {
        add { }
        remove { }
    }

    /// <inheritdoc/>
    public event Action<ExecutionNotice>? NoticeReceived;

    /// <inheritdoc/>
    public event Action<TaskId>? TaskChanged;

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged;

    /// <inheritdoc/>
    public event Action<DialogueTurnArrival>? TurnCompleted;

    /// <inheritdoc/>
    public Task<ErrorOr<ClientStartup>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.Exchange(ref _connected, 1) != 0)
        {
            return Task.FromResult<ErrorOr<ClientStartup>>(Startup(new TaskLoadReport([], [], [])));
        }

        TaskLoadReport report = _session.Restore();
        Connection = ClientConnectionState.Serverless;
        ConnectionChanged?.Invoke(new ClientConnectionChange(Connection));
        return Task.FromResult<ErrorOr<ClientStartup>>(Startup(report));
    }

    private static ErrorOr<T> Ok<T>(T value) => value;

    private ClientStartup Startup(TaskLoadReport report) =>
        new(
            _session.Summary,
            _warnings,
            [.. report.Failures.SelectMany(failure => failure.Errors)],
            _session.Now);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        _session.Notified -= OnNotified;
        _session.TaskChanged -= OnTaskChanged;
        _session.StreamChanged -= OnStreamChanged;
        _session.TurnCompleted -= OnTurnCompleted;
        await _session.DisposeAsync().ConfigureAwait(false);
    }

    private void OnNotified(ExecutionNotice notice) => NoticeReceived?.Invoke(notice);

    private void OnTaskChanged(TaskId task) => TaskChanged?.Invoke(task);

    private void OnStreamChanged(DialogueStreamUpdate update) => StreamChanged?.Invoke(update);

    private void OnTurnCompleted(DialogueTurnArrival arrival) => TurnCompleted?.Invoke(arrival);

    private sealed class LocalTasks(ITaskReader tasks) : IClientTasks
    {
        public Task<ErrorOr<IReadOnlyList<TaskSummary>>> SummariesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Ok(tasks.Summaries()));

        public Task<ErrorOr<TaskSnapshot>> FindAsync(TaskId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(tasks.Find(id));

        public Task<ErrorOr<TaskSnapshot>> FindByReferenceAsync(string reference, CancellationToken cancellationToken = default) =>
            Task.FromResult(tasks.FindByReference(reference));

        public Task<ErrorOr<IReadOnlyList<ExecutionSnapshot>>> LiveExecutionsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Ok(tasks.LiveExecutions()));
    }

    private sealed class LocalTaskActions(ITaskActionPort actions) : IClientTaskActions
    {
        public Task<ErrorOr<TaskSnapshot>> SubmitAsync(
            FlowTemplateView flow,
            StartInputs inputs,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(actions.Submit(flow, inputs));

        public Task<ErrorOr<Success>> PauseAsync(TaskId task, CancellationToken cancellationToken = default) =>
            Task.FromResult(actions.Pause(task));

        public Task<ErrorOr<Success>> ResumeTaskAsync(TaskId task, CancellationToken cancellationToken = default) =>
            Task.FromResult(actions.ResumeTask(task));

        public Task<ErrorOr<Success>> StopTaskAsync(TaskId task, CancellationToken cancellationToken = default) =>
            Task.FromResult(actions.StopTask(task));

        public Task<ErrorOr<Success>> RenameAsync(TaskId task, string title, CancellationToken cancellationToken = default) =>
            Task.FromResult(actions.Rename(task, title));

        public Task<ErrorOr<IReadOnlyList<TaskId>>> ClearSettledAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(actions.ClearSettled());

        public Task<ErrorOr<Success>> StopExecutionAsync(ExecutionId execution, CancellationToken cancellationToken = default) =>
            Task.FromResult(actions.StopExecution(execution));
    }

    private sealed class LocalDelivery(IPendingDelivery delivery) : IClientPendingDelivery
    {
        public Task<ErrorOr<Success>> AnswerAsync(
            TaskId task,
            string nodePath,
            string answer,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(delivery.Answer(task, nodePath, answer));

        public Task<ErrorOr<Success>> ApproveAsync(TaskId task, CancellationToken cancellationToken = default) =>
            Task.FromResult(delivery.Approve(task));
    }

    private sealed class LocalDialogue(IAssistantSessions assistant) : IClientDialogue
    {
        public Task<ErrorOr<SessionView?>> ActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<ErrorOr<SessionView?>>(assistant.Active);

        public Task<ErrorOr<IReadOnlyList<SessionView>>> AllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Ok(assistant.All()));

        public Task<ErrorOr<IReadOnlyList<SessionModeView>>> ModesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Ok(assistant.Modes));

        public Task<ErrorOr<SessionView>> CreateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(assistant.Create());

        public Task<ErrorOr<Success>> SwitchSessionAsync(TaskId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(assistant.SwitchSession(id));

        public Task<ErrorOr<Success>> ChangeModeAsync(TaskId id, string modeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(assistant.ChangeMode(id, modeKey));

        public Task<ErrorOr<Success>> ChangeToolsAsync(TaskId id, string tools, CancellationToken cancellationToken = default) =>
            Task.FromResult(assistant.ChangeTools(id, tools));

        public Task<ErrorOr<Success>> RenameAsync(TaskId id, string title, CancellationToken cancellationToken = default) =>
            Task.FromResult(assistant.Rename(id, title));

        public Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id, CancellationToken cancellationToken = default) =>
            assistant.HistoryAsync(id);

        public Task<ErrorOr<Success>> SendAsync(TaskId id, string input, CancellationToken cancellationToken = default) =>
            assistant.Send(id, input);

        public Task<ErrorOr<Success>> DeleteAsync(TaskId id, CancellationToken cancellationToken = default) =>
            assistant.DeleteAsync(id);
    }

    private sealed class LocalFlows(IFlowTemplates flows, IFlowLibraryPort library) : IClientFlows
    {
        public Task<ErrorOr<IReadOnlyList<FlowTemplateView>>> AllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Ok(flows.All()));

        public Task<ErrorOr<Success>> ReloadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(library.Reload());

        public Task<ErrorOr<FlowImportView>> ImportAsync(string source, CancellationToken cancellationToken = default) =>
            Task.FromResult(library.Import(source));

        public async Task<ErrorOr<FlowImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default)
        {
            ErrorOr<string> valid = ContentFileNames.Validate(fileName);
            if (valid.IsError)
            {
                return valid.ErrorsOrEmptyList;
            }

            string directory = TempDirectory();
            string temp = Path.Combine(directory, valid.Value);
            try
            {
                await File.WriteAllBytesAsync(temp, content, cancellationToken).ConfigureAwait(false);
                return library.Import(temp);
            }
            finally
            {
                TryDelete(directory);
            }
        }

        private static string TempDirectory()
        {
            string directory = Path.Combine(Path.GetTempPath(), $"kuroe-{Path.GetRandomFileName()}");
            Directory.CreateDirectory(directory);

            return directory;
        }

        private static void TryDelete(string directory)
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private sealed class LocalCatalog(ICatalogPort catalog) : IClientCatalog
    {
        public Task<ErrorOr<CatalogView>> ReadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<ErrorOr<CatalogView>>(catalog.Read());

        public Task<ErrorOr<Success>> AddProviderAsync(string name, string endpoint, string credential, CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.AddProvider(name, endpoint, credential));

        public Task<ErrorOr<Success>> SetProviderKeyAsync(string provider, string credential, CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.SetProviderKey(provider, credential));

        public Task<ErrorOr<Success>> RemoveProviderAsync(string provider, CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.RemoveProvider(provider));

        public Task<ErrorOr<Success>> AddModelAsync(string model, string provider, string providerModel, CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.AddModel(model, provider, providerModel));

        public Task<ErrorOr<ModelSelectionView>> SelectModelAsync(string model, CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.SelectModel(model));

        public Task<ErrorOr<ModelSelectionView>> UnselectModelAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.UnselectModel());

        public Task<ErrorOr<ModelRemovalView>> RemoveModelAsync(string model, CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.RemoveModel(model));

        public Task<ErrorOr<string>> ExportAsync(string target, CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.Export(target));

        public async Task<ErrorOr<byte[]>> ExportContentAsync(CancellationToken cancellationToken = default)
        {
            string directory = TempDirectory();
            string temp = Path.Combine(directory, "catalog.json");
            try
            {
                ErrorOr<string> exported = catalog.Export(temp);
                return exported.IsError
                    ? exported.ErrorsOrEmptyList
                    : Ok(await File.ReadAllBytesAsync(exported.Value, cancellationToken).ConfigureAwait(false));
            }
            finally
            {
                TryDelete(directory);
            }
        }

        public Task<ErrorOr<CatalogImportView>> ImportAsync(string source, CancellationToken cancellationToken = default) =>
            Task.FromResult(catalog.Import(source));

        public async Task<ErrorOr<CatalogImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default)
        {
            ErrorOr<string> valid = ContentFileNames.Validate(fileName);
            if (valid.IsError)
            {
                return valid.ErrorsOrEmptyList;
            }

            string directory = TempDirectory();
            string temp = Path.Combine(directory, valid.Value);
            try
            {
                await File.WriteAllBytesAsync(temp, content, cancellationToken).ConfigureAwait(false);
                ErrorOr<CatalogImportView> imported = catalog.Import(temp);
                return imported.IsError ? imported.ErrorsOrEmptyList : imported.Value with { Source = valid.Value };
            }
            finally
            {
                TryDelete(directory);
            }
        }

        private static string TempDirectory()
        {
            string directory = Path.Combine(Path.GetTempPath(), $"kuroe-{Path.GetRandomFileName()}");
            Directory.CreateDirectory(directory);

            return directory;
        }

        private static void TryDelete(string directory)
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private sealed class LocalSettings(ISettingsPort settings) : IClientSettings
    {
        public string UserLayerFile => settings.UserLayerFile;

        public Task<ErrorOr<IReadOnlyList<SettingSectionView>>> SectionsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Ok<IReadOnlyList<SettingSectionView>>(
                [.. settings.Sections().Select(section => section with
                {
                    Entries = [.. section.Entries.Select(entry => entry with { Editable = settings.Editable(entry.Path) })],
                })]));

        public Task<ErrorOr<ChangeEffectView>> ChangeAsync(string path, string value, CancellationToken cancellationToken = default) =>
            Task.FromResult(settings.Change(path, value));

        public Task<ErrorOr<ChangeEffectView>> ClearAsync(string path, CancellationToken cancellationToken = default) =>
            Task.FromResult(settings.Clear(path));

        public Task<ErrorOr<bool>> FromUserLayerAsync(string path, CancellationToken cancellationToken = default) =>
            Task.FromResult<ErrorOr<bool>>(settings.FromUserLayer(path));
    }

    private sealed class LocalTools(IToolCatalog tools) : IClientTools
    {
        public Task<ErrorOr<IReadOnlyList<ToolCatalogEntry>>> AllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Ok(tools.All()));

        public Task<ErrorOr<IReadOnlyList<string>>> PrefixesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Ok(tools.Prefixes()));
    }
}
