using System.Text;
using System.Text.Json;
using ErrorOr;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Transport.Contract;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Client;

/// <summary>面向显示的客户端会话的网络实现：协议请求经传输抽象发出，事件经传输事件流翻译并检测断档。</summary>
public sealed class KuroeNetworkClientSession : IClientSession
{
    private const long NoSequence = -1;
    private readonly ITransport _transport;
    private long _lastSequence = NoSequence;
    private CancellationTokenSource? _eventsCancellation;

    /// <summary>以传输与基础地址建立网络客户端会话。</summary>
    /// <param name="transport">传输实现。</param>
    public KuroeNetworkClientSession(ITransport transport)
    {
        _transport = transport;
        Tasks = new NetworkTasks(this);
        Actions = new NetworkActions(this);
        Delivery = new NetworkDelivery(this);
        Dialogue = new NetworkDialogue(this);
        Flows = new NetworkFlows(this);
        Catalog = new NetworkCatalog(this);
        Settings = new NetworkSettings(this);
        Tools = new NetworkTools(this);
        _transport.ConnectionChanged += OnTransportConnection;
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
    public StartupSummary Summary { get; private set; } = new(null, 0, 0, 0, 0);

    /// <inheritdoc/>
    public DateTimeOffset Now => DateTimeOffset.UtcNow + _serverOffset;

    /// <inheritdoc/>
    public ClientConnectionState Connection { get; private set; } = ClientConnectionState.Disconnected;

    /// <inheritdoc/>
    public event Action<ClientConnectionChange>? ConnectionChanged;

    /// <inheritdoc/>
    public event Action? ResyncRequired;

    /// <inheritdoc/>
    public event Action<ExecutionNotice>? NoticeReceived;

    /// <inheritdoc/>
    public event Action<TaskId>? TaskChanged;

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged;

    /// <inheritdoc/>
    public event Action<DialogueTurnArrival>? TurnCompleted;

    private TimeSpan _serverOffset;

    /// <inheritdoc/>
    public async Task<ErrorOr<ClientStartup>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        ResetSequence();
        ErrorOr<TransportReply> reply = await SendRawAsync(
            new TransportRequest(ProtocolOperations.Handshake),
            cancellationToken).ConfigureAwait(false);
        if (reply.IsError)
        {
            SetConnection(ClientConnectionState.Disconnected, FirstDescription(reply.ErrorsOrEmptyList));

            return reply.ErrorsOrEmptyList;
        }

        ErrorOr<TransportReply> successful = EnsureSuccess(reply.Value);
        if (successful.IsError)
        {
            SetConnection(ClientConnectionState.Disconnected, FirstDescription(successful.ErrorsOrEmptyList));

            return successful.ErrorsOrEmptyList;
        }

        ErrorOr<HandshakeReply> handshake = ProtocolParser.Handshake(successful.Value.Body);
        if (handshake.IsError)
        {
            SetConnection(ClientConnectionState.Disconnected, FirstDescription(handshake.ErrorsOrEmptyList));

            return handshake.ErrorsOrEmptyList;
        }

        if (!string.Equals(handshake.Value.Version, ProtocolOperations.Version, StringComparison.Ordinal))
        {
            Error error = Error.Failure(
                ProtocolErrorCodes.Version,
                $"协议版本不匹配：客户端 {ProtocolOperations.Version}，服务端 {handshake.Value.Version}。");
            SetConnection(ClientConnectionState.Disconnected, error.Description);

            return [error];
        }

        Summary = handshake.Value.Summary;
        _serverOffset = handshake.Value.ServerTime - DateTimeOffset.UtcNow;
        SetConnection(ClientConnectionState.Connected);
        StartEvents();
        return new ClientStartup(
            handshake.Value.Summary,
            handshake.Value.Warnings,
            handshake.Value.RecoveryFailures,
            handshake.Value.ServerTime);
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _transport.ConnectionChanged -= OnTransportConnection;
        _eventsCancellation?.Cancel();
        _eventsCancellation?.Dispose();
        return _transport.DisposeAsync();
    }

    private void StartEvents()
    {
        _eventsCancellation?.Cancel();
        _eventsCancellation?.Dispose();
        _eventsCancellation = new CancellationTokenSource();
        CancellationToken token = _eventsCancellation.Token;
        _ = Task.Run(() => RunEventsAsync(token));
    }

    private async Task RunEventsAsync(CancellationToken cancellationToken)
    {
        try
        {
            ErrorOr<ITransportEventFeed> feed = await _transport.OpenEventsAsync(cancellationToken)
                .ConfigureAwait(false);
            if (feed.IsError)
            {
                SetConnection(ClientConnectionState.Reconnecting, FirstDescription(feed.ErrorsOrEmptyList));
                ResyncRequired?.Invoke();

                return;
            }

            await using (feed.Value)
            {
                await foreach (TransportEvent item in feed.Value.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    if (string.Equals(item.Name, "ready", StringComparison.Ordinal))
                    {
                        // 新连接从就绪事件重新编号，序号从该事件起算。
                        ResetSequence();
                    }

                    if (item.Sequence is { } sequence)
                    {
                        long previous = Interlocked.Read(ref _lastSequence);
                        if (previous != NoSequence && (sequence > previous + 1 || sequence <= previous))
                        {
                            ResyncRequired?.Invoke();
                        }

                        Interlocked.Exchange(ref _lastSequence, sequence);
                    }

                    ErrorOr<ClientEvent> parsed = ProtocolParser.Event(new TransportEventMessage(item.Name, item.Data));
                    if (parsed.IsError)
                    {
                        ResyncRequired?.Invoke();
                        continue;
                    }

                    Dispatch(parsed.Value);
                }
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                SetConnection(ClientConnectionState.Reconnecting, "事件流已结束。");
                ResyncRequired?.Invoke();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            SetConnection(ClientConnectionState.Reconnecting, ex.Message);
            ResyncRequired?.Invoke();
        }
    }

    private static string? FirstDescription(List<Error> errors) =>
        errors.Count > 0 ? errors[0].Description : null;

    private void ResetSequence() => Interlocked.Exchange(ref _lastSequence, NoSequence);

    private void Dispatch(ClientEvent item)
    {
        switch (item)
        {
            case ClientEvent.Ready:
                break;

            case ClientEvent.Notice notice:
                NoticeReceived?.Invoke(new ExecutionNotice(notice.Level, notice.Text));
                break;

            case ClientEvent.TaskChanged changed:
                TaskChanged?.Invoke(changed.Task);
                break;

            case ClientEvent.TurnCompleted turn:
                TurnCompleted?.Invoke(turn.Arrival);
                break;

            case ClientEvent.StreamInput input:
                StreamChanged?.Invoke(input.Update);
                break;

            case ClientEvent.StreamReply reply:
                StreamChanged?.Invoke(reply.Update);
                break;

            case ClientEvent.StreamBlock block:
                StreamChanged?.Invoke(block.Update);
                break;
        }
    }

    private void OnTransportConnection(TransportConnectionChange change)
    {
        ClientConnectionState state = change.State switch
        {
            TransportConnectionState.Connecting => ClientConnectionState.Connecting,
            TransportConnectionState.Connected => ClientConnectionState.Connected,
            TransportConnectionState.Reconnecting => ClientConnectionState.Reconnecting,
            _ => ClientConnectionState.Disconnected,
        };
        bool reconnected = state == ClientConnectionState.Connected
            && Connection == ClientConnectionState.Reconnecting;
        if (state is ClientConnectionState.Disconnected or ClientConnectionState.Reconnecting)
        {
            ResetSequence();
        }

        SetConnection(state, change.Message);
        if (reconnected)
        {
            ResyncRequired?.Invoke();
        }
    }

    private void SetConnection(ClientConnectionState state, string? message = null)
    {
        if (Connection == state)
        {
            return;
        }

        Connection = state;
        ConnectionChanged?.Invoke(new ClientConnectionChange(state, message));
    }

    private async Task<ErrorOr<TransportReply>> SendRawAsync(
        TransportRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _transport.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return [Error.Failure(TransportErrorCodes.Connection, ex.Message)];
        }
    }

    private async Task<ErrorOr<T>> SendAsync<T>(
        string operation,
        Func<string, ErrorOr<T>> parse,
        string? body = null,
        byte[]? content = null,
        CancellationToken cancellationToken = default)
    {
        ErrorOr<TransportReply> reply = await SendRawAsync(
            new TransportRequest(operation, body, content),
            cancellationToken).ConfigureAwait(false);
        if (reply.IsError)
        {
            return reply.ErrorsOrEmptyList;
        }

        ErrorOr<TransportReply> successful = EnsureSuccess(reply.Value);
        if (successful.IsError)
        {
            return successful.ErrorsOrEmptyList;
        }

        return parse(successful.Value.Body);
    }

    private async Task<ErrorOr<Success>> SendActionAsync(
        string operation,
        string? body = null,
        byte[]? content = null,
        CancellationToken cancellationToken = default)
    {
        ErrorOr<TransportReply> reply = await SendRawAsync(
            new TransportRequest(operation, body, content),
            cancellationToken).ConfigureAwait(false);
        if (reply.IsError)
        {
            return reply.ErrorsOrEmptyList;
        }

        ErrorOr<TransportReply> successful = EnsureSuccess(reply.Value);
        return successful.IsError ? successful.ErrorsOrEmptyList : Result.Success;
    }

    private static ErrorOr<T> Ok<T>(T value) => value;

    private static ErrorOr<TransportReply> EnsureSuccess(TransportReply reply)
    {
        if (reply.Succeeded)
        {
            return reply;
        }

        ErrorOr<IReadOnlyList<Error>> errors = ProtocolParser.Errors(reply.Body);
        if (errors.IsError)
        {
            return errors.ErrorsOrEmptyList;
        }

        return errors.Value.Count == 0
            ? [Error.Failure(TransportErrorCodes.Invalid, "服务端返回失败但没有错误说明。")]
            : [.. errors.Value];
    }

    private static ErrorOr<IReadOnlyList<TaskSummary>> ParseTaskList(string body) => ProtocolParser.TaskList(body);

    private static string Json(Action<Utf8JsonWriter> write)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            write(writer);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private sealed class NetworkTasks(KuroeNetworkClientSession owner) : IClientTasks
    {
        public Task<ErrorOr<IReadOnlyList<TaskSummary>>> SummariesAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.Tasks, ParseTaskList, cancellationToken: cancellationToken);

        public Task<ErrorOr<TaskSnapshot>> FindAsync(TaskId id, CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.Task(id.Value), ProtocolParser.Task, cancellationToken: cancellationToken);

        public async Task<ErrorOr<TaskSnapshot>> FindByReferenceAsync(string reference, CancellationToken cancellationToken = default)
        {
            if (TaskId.TryParse(reference, out TaskId id))
            {
                return await owner.SendAsync(
                    ProtocolOperations.Task(id.Value),
                    ProtocolParser.Task,
                    cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            ErrorOr<IReadOnlyList<TaskSummary>> all = await SummariesAsync(cancellationToken).ConfigureAwait(false);
            if (all.IsError)
            {
                return all.ErrorsOrEmptyList;
            }

            TaskSummary[] matches = [.. all.Value.Where(summary => summary.Id.MatchesShort(reference))];

            return matches.Length switch
            {
                1 => await owner.SendAsync(
                    ProtocolOperations.Task(matches[0].Id.Value),
                    ProtocolParser.Task,
                    cancellationToken: cancellationToken).ConfigureAwait(false),
                > 1 => [Error.Validation(FlowErrorCodes.TaskNotFound, $"任务引用 {reference} 匹配多个任务，请给出完整键。")],
                _ => [Error.NotFound(FlowErrorCodes.TaskNotFound, $"没有任务 {reference}。")],
            };
        }

        public Task<ErrorOr<IReadOnlyList<ExecutionSnapshot>>> LiveExecutionsAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.LiveExecutions, ProtocolParser.Executions, cancellationToken: cancellationToken);
    }

    private sealed class NetworkActions(KuroeNetworkClientSession owner) : IClientTaskActions
    {
        public async Task<ErrorOr<TaskSnapshot>> SubmitAsync(
            FlowTemplateView flow,
            StartInputs inputs,
            CancellationToken cancellationToken = default)
        {
            string body = Json(writer =>
            {
                writer.WriteStartObject();
                writer.WriteString("flow", flow.Name);
                writer.WriteString("implementation", flow.Implementation.Value);
                writer.WriteStartObject("inputs");
                foreach (StartInput input in inputs.Values)
                {
                    writer.WriteString(input.Port.Value, input.Text);
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
            });
            return await owner.SendAsync(ProtocolOperations.SubmitTask, ProtocolParser.Task, body, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        public Task<ErrorOr<Success>> PauseAsync(TaskId task, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.PauseTask(task.Value), cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> ResumeTaskAsync(TaskId task, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.ResumeTask(task.Value), cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> StopTaskAsync(TaskId task, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.StopTask(task.Value), cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> RenameAsync(TaskId task, string title, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.RenameTask(task.Value),
                Json(writer => { writer.WriteStartObject(); writer.WriteString("title", title); writer.WriteEndObject(); }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<IReadOnlyList<TaskId>>> ClearSettledAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.ClearTasks, ProtocolParser.Cleared, cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> StopExecutionAsync(ExecutionId execution, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.StopExecution(execution.Value.ToString()), cancellationToken: cancellationToken);
    }

    private sealed class NetworkDelivery(KuroeNetworkClientSession owner) : IClientPendingDelivery
    {
        public Task<ErrorOr<Success>> AnswerAsync(TaskId task, string nodePath, string answer, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.AnswerTask(task.Value),
                Json(writer =>
                {
                    writer.WriteStartObject();
                    writer.WriteString("node", nodePath);
                    writer.WriteString("answer", answer);
                    writer.WriteEndObject();
                }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> ApproveAsync(TaskId task, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.ApproveTask(task.Value), cancellationToken: cancellationToken);
    }

    private sealed class NetworkDialogue(KuroeNetworkClientSession owner) : IClientDialogue
    {
        public async Task<ErrorOr<SessionView?>> ActiveAsync(CancellationToken cancellationToken = default)
        {
            ErrorOr<TransportReply> reply = await owner.SendRawAsync(
                new TransportRequest(ProtocolOperations.ActiveSession),
                cancellationToken).ConfigureAwait(false);
            if (reply.IsError)
            {
                return reply.ErrorsOrEmptyList;
            }

            if (reply.Value.Succeeded && reply.Value.Body.Length == 0)
            {
                return (SessionView?)null;
            }

            ErrorOr<TransportReply> successful = EnsureSuccess(reply.Value);
            if (successful.IsError)
            {
                return successful.ErrorsOrEmptyList;
            }

            ErrorOr<SessionView> session = ProtocolParser.Session(successful.Value.Body);

            return session.IsError ? session.ErrorsOrEmptyList : session.Value;
        }

        public Task<ErrorOr<IReadOnlyList<SessionView>>> AllAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.Sessions, ProtocolParser.Sessions, cancellationToken: cancellationToken);

        public Task<ErrorOr<IReadOnlyList<SessionModeView>>> ModesAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.SessionModes, ProtocolParser.SessionModes, cancellationToken: cancellationToken);

        public Task<ErrorOr<SessionView>> CreateAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.CreateSession, ProtocolParser.Session, cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> SwitchSessionAsync(TaskId id, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.SelectSession(id.Value), cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> ChangeModeAsync(TaskId id, string modeKey, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.SessionMode(id.Value),
                Json(writer => { writer.WriteStartObject(); writer.WriteString("mode", modeKey); writer.WriteEndObject(); }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> ChangeToolsAsync(TaskId id, string tools, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.SessionTools(id.Value),
                Json(writer => { writer.WriteStartObject(); writer.WriteString("tools", tools); writer.WriteEndObject(); }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> RenameAsync(TaskId id, string title, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.RenameSession(id.Value),
                Json(writer => { writer.WriteStartObject(); writer.WriteString("title", title); writer.WriteEndObject(); }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id, CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.SessionHistory(id.Value), ProtocolParser.History, cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> SendAsync(TaskId id, string input, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.SendMessage(id.Value),
                Json(writer => { writer.WriteStartObject(); writer.WriteString("input", input); writer.WriteEndObject(); }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> DeleteAsync(TaskId id, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.DeleteSession(id.Value), cancellationToken: cancellationToken);
    }

    private sealed class NetworkFlows(KuroeNetworkClientSession owner) : IClientFlows
    {
        public Task<ErrorOr<IReadOnlyList<FlowTemplateView>>> AllAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.Flows, ProtocolParser.Flows, cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> ReloadAsync(CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.ReloadFlows, cancellationToken: cancellationToken);

        public async Task<ErrorOr<FlowImportView>> ImportAsync(string source, CancellationToken cancellationToken = default)
        {
            try
            {
                return await ImportContentAsync(
                    Path.GetFileName(source),
                    await File.ReadAllBytesAsync(source, cancellationToken).ConfigureAwait(false),
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return [Error.Failure(FlowErrorCodes.FlowRead, $"读取 {source} 失败：{ex.Message}")];
            }
        }

        public async Task<ErrorOr<FlowImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default)
        {
            ErrorOr<string> valid = ContentFileNames.Validate(fileName);
            if (valid.IsError)
            {
                return valid.ErrorsOrEmptyList;
            }

            ErrorOr<FlowImportReply> imported = await owner.SendAsync(
                ProtocolOperations.ImportFlowContent(valid.Value),
                ProtocolParser.Imported,
                content: content,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            return imported.IsError
                ? imported.ErrorsOrEmptyList
                : new FlowImportView(imported.Value.Target, imported.Value.Flows, imported.Value.Nodes, imported.Value.Notes);
        }
    }

    private sealed class NetworkCatalog(KuroeNetworkClientSession owner) : IClientCatalog
    {
        public Task<ErrorOr<CatalogView>> ReadAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.Catalog, ProtocolParser.Catalog, cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> AddProviderAsync(string name, string endpoint, string credential, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.AddProvider,
                Json(writer =>
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", name);
                    writer.WriteString("endpoint", endpoint);
                    writer.WriteString("credential", credential);
                    writer.WriteEndObject();
                }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> SetProviderKeyAsync(string provider, string credential, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.SetProviderKey(provider),
                Json(writer => { writer.WriteStartObject(); writer.WriteString("credential", credential); writer.WriteEndObject(); }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> RemoveProviderAsync(string provider, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(ProtocolOperations.RemoveProvider(provider), cancellationToken: cancellationToken);

        public Task<ErrorOr<Success>> AddModelAsync(string model, string provider, string providerModel, CancellationToken cancellationToken = default) =>
            owner.SendActionAsync(
                ProtocolOperations.AddModel,
                Json(writer =>
                {
                    writer.WriteStartObject();
                    writer.WriteString("model", model);
                    writer.WriteString("provider", provider);
                    writer.WriteString("providerModel", providerModel);
                    writer.WriteEndObject();
                }),
                cancellationToken: cancellationToken);

        public Task<ErrorOr<ModelSelectionView>> SelectModelAsync(string model, CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.SelectModel(model), ProtocolParser.Selection, cancellationToken: cancellationToken);

        public Task<ErrorOr<ModelSelectionView>> UnselectModelAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.UnselectModel, ProtocolParser.Selection, cancellationToken: cancellationToken);

        public Task<ErrorOr<ModelRemovalView>> RemoveModelAsync(string model, CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.RemoveModel(model), ProtocolParser.Removal, cancellationToken: cancellationToken);

        public async Task<ErrorOr<string>> ExportAsync(string target, CancellationToken cancellationToken = default)
        {
            ErrorOr<byte[]> content = await ExportContentAsync(cancellationToken).ConfigureAwait(false);
            if (content.IsError)
            {
                return content.ErrorsOrEmptyList;
            }

            try
            {
                await File.WriteAllBytesAsync(target, content.Value, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [Error.Failure(FlowErrorCodes.FlowWrite, $"写入 {target} 失败：{ex.Message}")];
            }
            catch (ArgumentException ex)
            {
                return [Error.Validation(FlowErrorCodes.FlowInvalidPath, $"文件参数不是合法路径：{target}（{ex.Message}）")];
            }

            return target;
        }

        public async Task<ErrorOr<byte[]>> ExportContentAsync(CancellationToken cancellationToken = default)
        {
            ErrorOr<TransportReply> reply = await owner.SendRawAsync(
                new TransportRequest(ProtocolOperations.DownloadCatalog),
                cancellationToken).ConfigureAwait(false);
            if (reply.IsError)
            {
                return reply.ErrorsOrEmptyList;
            }

            ErrorOr<TransportReply> successful = EnsureSuccess(reply.Value);
            return successful.IsError
                ? successful.ErrorsOrEmptyList
                : Ok(reply.Value.Content ?? []);
        }

        public async Task<ErrorOr<CatalogImportView>> ImportAsync(string source, CancellationToken cancellationToken = default)
        {
            try
            {
                string path = Path.GetFullPath(source);
                ErrorOr<CatalogImportView> imported = await ImportContentAsync(
                    Path.GetFileName(path),
                    await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false),
                    cancellationToken).ConfigureAwait(false);
                return imported.IsError ? imported.ErrorsOrEmptyList : imported.Value with { Source = path };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return [Error.Failure(FlowErrorCodes.FlowRead, $"读取 {source} 失败：{ex.Message}")];
            }
        }

        public async Task<ErrorOr<CatalogImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default)
        {
            ErrorOr<string> valid = ContentFileNames.Validate(fileName);
            if (valid.IsError)
            {
                return valid.ErrorsOrEmptyList;
            }

            ErrorOr<CatalogImportView> imported = await owner.SendAsync(
                ProtocolOperations.ImportCatalogContent(valid.Value),
                ProtocolParser.CatalogImported,
                content: content,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            return imported.IsError ? imported.ErrorsOrEmptyList : imported.Value with { Source = valid.Value };
        }
    }

    private sealed class NetworkSettings(KuroeNetworkClientSession owner) : IClientSettings
    {
        private string _userLayerFile = string.Empty;

        public string UserLayerFile => _userLayerFile;

        public async Task<ErrorOr<IReadOnlyList<SettingSectionView>>> SectionsAsync(CancellationToken cancellationToken = default)
        {
            ErrorOr<SettingsReply> reply = await ReadSettingsAsync(cancellationToken).ConfigureAwait(false);
            return reply.IsError ? reply.ErrorsOrEmptyList : Ok(reply.Value.Sections);
        }

        private async Task<ErrorOr<SettingsReply>> ReadSettingsAsync(CancellationToken cancellationToken)
        {
            ErrorOr<SettingsReply> reply = await owner.SendAsync(
                ProtocolOperations.Settings,
                ProtocolParser.Settings,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!reply.IsError)
            {
                _userLayerFile = reply.Value.UserLayerFile;
            }

            return reply;
        }

        public async Task<ErrorOr<ChangeEffectView>> ChangeAsync(string path, string value, CancellationToken cancellationToken = default)
        {
            ErrorOr<ChangeEffectView> written = await owner.SendAsync(
                ProtocolOperations.SetSetting,
                ProtocolParser.Effect,
                Json(writer =>
                {
                    writer.WriteStartObject();
                    writer.WriteString("path", path);
                    writer.WriteString("value", value);
                    writer.WriteEndObject();
                }),
                cancellationToken: cancellationToken).ConfigureAwait(false);
            return written;
        }

        public Task<ErrorOr<ChangeEffectView>> ClearAsync(string path, CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.ClearSetting(path), ProtocolParser.Effect, cancellationToken: cancellationToken);

        public async Task<ErrorOr<bool>> FromUserLayerAsync(string path, CancellationToken cancellationToken = default)
        {
            ErrorOr<SettingsReply> reply = await ReadSettingsAsync(cancellationToken).ConfigureAwait(false);
            if (reply.IsError)
            {
                return reply.ErrorsOrEmptyList;
            }

            return reply.Value.Sections
                .SelectMany(section => section.Entries)
                .Any(entry => string.Equals(entry.Path, path, StringComparison.Ordinal) && entry.FromUserLayer);
        }

    }

    private sealed class NetworkTools(KuroeNetworkClientSession owner) : IClientTools
    {
        public Task<ErrorOr<IReadOnlyList<ToolCatalogEntry>>> AllAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.Tools, ProtocolParser.Tools, cancellationToken: cancellationToken);

        public Task<ErrorOr<IReadOnlyList<string>>> PrefixesAsync(CancellationToken cancellationToken = default) =>
            owner.SendAsync(ProtocolOperations.ToolPrefixes, ProtocolParser.ToolPrefixes, cancellationToken: cancellationToken);
    }
}
