using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Model;

namespace Kuroe.Transport.Http.Protocol;

/// <summary>网络应答与事件 JSON 的解析：把传输正文映射回只读视图，不携带页面与传输实现。</summary>
public static class ProtocolParser
{
    /// <summary>读取错误体，解析失败时返回格式错误。</summary>
    public static ErrorOr<IReadOnlyList<Error>> Errors(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("errors", out JsonElement errors)
                || errors.ValueKind != JsonValueKind.Array)
            {
                return [Error.Failure(ProtocolErrorCodes.Format, "错误体缺少 errors 数组。")];
            }

            List<Error> result = [];
            foreach (JsonElement item in errors.EnumerateArray())
            {
                string code = Text(item, "code") ?? ProtocolErrorCodes.Format;
                string description = Text(item, "description") ?? string.Empty;
                string? kind = Text(item, "type");
                result.Add(kind is { Length: > 0 } && Enum.TryParse(kind, ignoreCase: true, out ErrorType type)
                    ? Error.Custom((int)type, code, description, null)
                    : Error.Failure(code, description));
            }

            return Ok<IReadOnlyList<Error>>(result);
        }
        catch (JsonException ex)
        {
            return [Error.Failure(ProtocolErrorCodes.Format, $"错误体不是合法 JSON：{ex.Message}")];
        }
    }

    /// <summary>握手应答。</summary>
    public static ErrorOr<HandshakeReply> Handshake(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            string version = Text(root, "version") ?? string.Empty;
            string? model = NullableText(root, "model");
            DateTimeOffset serverTime = NumberTime(root, "serverTime") ?? DateTimeOffset.MinValue;
            int providers = Int(root, "providers");
            int models = Int(root, "models");
            int flows = Int(root, "flows");
            int tools = Int(root, "tools");
            Error[] warnings = ErrorArray(root, "warnings");
            Error[] failures = ErrorArray(root, "recoveryFailures");
            return new HandshakeReply(
                version,
                new StartupSummary(model, providers, models, flows, tools),
                warnings,
                failures,
                serverTime);
        }
        catch (JsonException ex)
        {
            return [Error.Failure(ProtocolErrorCodes.Format, $"握手应答不是合法 JSON：{ex.Message}")];
        }
    }

    /// <summary>任务概要列表。</summary>
    public static ErrorOr<IReadOnlyList<TaskSummary>> TaskList(string json) =>
        ReadList(json, TaskSummaryOf);

    /// <summary>任务快照。</summary>
    public static ErrorOr<TaskSnapshot> Task(string json) => ReadDocument(json, TaskOf);

    /// <summary>执行列表。</summary>
    public static ErrorOr<IReadOnlyList<ExecutionSnapshot>> Executions(string json) =>
        ReadList(json, ExecutionOf);

    /// <summary>流程模板列表。</summary>
    public static ErrorOr<IReadOnlyList<FlowTemplateView>> Flows(string json) =>
        ReadList(json, FlowTemplateOf);

    /// <summary>会话列表。</summary>
    public static ErrorOr<IReadOnlyList<SessionView>> Sessions(string json) =>
        ReadList(json, SessionOf);

    /// <summary>单个会话。</summary>
    public static ErrorOr<SessionView> Session(string json) => ReadDocument(json, SessionOf);

    /// <summary>会话模式。</summary>
    public static ErrorOr<IReadOnlyList<SessionModeView>> SessionModes(string json) =>
        ReadList(json, item => new SessionModeView(
            Text(item, "key") ?? string.Empty,
            Text(item, "label") ?? string.Empty));

    /// <summary>会话历史。</summary>
    public static ErrorOr<DialogueHistoryView> History(string json) =>
        ReadDocument(json, HistoryOf);

    /// <summary>目录视图。</summary>
    public static ErrorOr<CatalogView> Catalog(string json) => ReadDocument(json, CatalogOf);

    /// <summary>设置视图。</summary>
    public static ErrorOr<SettingsReply> Settings(string json) =>
        ReadDocument(json, root => new SettingsReply(
            Text(root, "userLayerFile") ?? string.Empty,
            [.. ArrayProperty(root, "sections").Select(section => new SettingSectionView(
                Text(section, "name") ?? string.Empty,
                [.. ArrayProperty(section, "entries").Select(entry => new SettingEntryView(
                    Text(entry, "path") ?? string.Empty,
                    Text(entry, "name") ?? string.Empty,
                    Text(entry, "value") ?? string.Empty,
                    Bool(entry, "fromUserLayer"),
                    Text(entry, "valueHint") ?? string.Empty,
                    Bool(entry, "editable")))]))]));

    /// <summary>工具列表。</summary>
    public static ErrorOr<IReadOnlyList<ToolCatalogEntry>> Tools(string json) =>
        ReadList(json, item => new ToolCatalogEntry(
            Text(item, "path") ?? string.Empty,
            Text(item, "name") ?? string.Empty,
            Text(item, "description") ?? string.Empty,
            Text(item, "parameters") ?? string.Empty,
            NullableText(item, "configuration")));

    /// <summary>工具白名单的可选路径前缀。</summary>
    public static ErrorOr<IReadOnlyList<string>> ToolPrefixes(string json) =>
        ReadList(json, item => item.GetString() ?? string.Empty);

    /// <summary>清理任务结果。</summary>
    public static ErrorOr<IReadOnlyList<TaskId>> Cleared(string json) =>
        ReadDocument(json, root => (IReadOnlyList<TaskId>)[.. ArrayProperty(root, "cleared").Select(item => new TaskId(item.GetString() ?? string.Empty))]);

    /// <summary>选择结果。</summary>
    public static ErrorOr<ModelSelectionView> Selection(string json) =>
        ReadDocument(json, root => new ModelSelectionView(Bool(root, "changed"), EffectOf(root)));

    /// <summary>注销结果。</summary>
    public static ErrorOr<ModelRemovalView> Removal(string json) =>
        ReadDocument(json, root => new ModelRemovalView(EffectOf(root), ErrorArray(root, "failures")));

    /// <summary>导出路径结果。</summary>
    public static ErrorOr<string> Exported(string json) => ReadDocument(json, root => Text(root, "path") ?? string.Empty);

    /// <summary>导入结果。</summary>
    public static ErrorOr<FlowImportReply> Imported(string json) =>
        ReadDocument(json, root => new FlowImportReply(
            Text(root, "target") ?? string.Empty,
            Int(root, "flows"),
            Int(root, "nodes"),
            Strings(root, "notes")));

    /// <summary>目录导入结果。</summary>
    public static ErrorOr<CatalogImportView> CatalogImported(string json) =>
        ReadDocument(json, root => new CatalogImportView(
            Text(root, "source") ?? string.Empty,
            Strings(root, "notes"),
            Strings(root, "placeholderProviders")));

    /// <summary>改动影响。</summary>
    public static ErrorOr<ChangeEffectView> Effect(string json) =>
        ReadDocument(json, EffectOf);

    /// <summary>事件名与正文转客户端事件。</summary>
    public static ErrorOr<ClientEvent> Event(TransportEventMessage message) => message.Name switch
    {
        "ready" => new ClientEvent.Ready(),
        "notice" => NoticeEvent(message.Data),
        "task" => TaskEvent(message.Data),
        "turn" => TurnEvent(message.Data),
        "stream" => StreamEvent(message.Data),
        _ => [Error.Failure(ProtocolErrorCodes.Format, $"未知事件 {message.Name}。")],
    };

    private static ErrorOr<ClientEvent> NoticeEvent(string json) =>
        ReadDocument<ClientEvent>(json, root => new ClientEvent.Notice(
            Enum.TryParse(Text(root, "level"), true, out NoticeLevel level) ? level : NoticeLevel.Information,
            Text(root, "text") ?? string.Empty));

    private static ErrorOr<ClientEvent> TaskEvent(string json) =>
        ReadDocument<ClientEvent>(json, root => new ClientEvent.TaskChanged(new TaskId(Text(root, "id") ?? string.Empty)));

    private static ErrorOr<ClientEvent> TurnEvent(string json) =>
        ReadDocument<ClientEvent>(json, root => new ClientEvent.TurnCompleted(new DialogueTurnArrival(
            new TaskId(Text(root, "session") ?? string.Empty),
            ErrorArray(root, "errors"))));

    private static ErrorOr<ClientEvent> StreamEvent(string json) =>
        ReadDocument<ClientEvent>(json, root =>
        {
            TaskId session = new(Text(root, "session") ?? string.Empty);
            return (Text(root, "kind")) switch
            {
                "input" => new ClientEvent.StreamInput(new DialogueStreamUpdate.Input(session, Text(root, "text") ?? string.Empty)),
                "reply" => new ClientEvent.StreamReply(new DialogueStreamUpdate.Reply(session, Text(root, "delta") ?? string.Empty)),
                "block" => new ClientEvent.StreamBlock(new DialogueStreamUpdate.Block(
                    session,
                    Text(root, "key") ?? string.Empty,
                    Text(root, "blockKind") ?? string.Empty,
                    Text(root, "text") ?? string.Empty,
                    Enum.TryParse(Text(root, "level"), true, out ProcessRecordLevel level)
                        ? level
                        : ProcessRecordLevel.Information)),
                _ => throw new JsonException("未知流式事件类型。"),
            };
        });

    private static ErrorOr<T> Ok<T>(T value) => value;

    private static ErrorOr<IReadOnlyList<T>> ReadList<T>(string json, Func<JsonElement, T> read) =>
        ReadDocument(json, root => (IReadOnlyList<T>)[.. Array(root).Select(read)]);

    private static ErrorOr<T> ReadDocument<T>(string json, Func<JsonElement, T> read)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return read(document.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            return [Error.Failure(ProtocolErrorCodes.Format, $"应答解析失败：{ex.Message}")];
        }
    }

    private static TaskSummary TaskSummaryOf(JsonElement root) =>
        new(
            new TaskId(Text(root, "id") ?? string.Empty),
            Text(root, "title") ?? string.Empty,
            Text(root, "flow") ?? string.Empty,
            Enum.TryParse(Text(root, "state"), true, out TaskState state) ? state : TaskState.Running,
            Int(root, "liveExecutions"),
            Int(root, "progress"),
            Int(root, "totalSteps"),
            Int(root, "pending"),
            Time(root, "createdAt"),
            Time(root, "lastActivityAt"));

    private static TaskSnapshot TaskOf(JsonElement root)
    {
        TaskSnapshot task = new(
            new TaskId(Text(root, "id") ?? string.Empty),
            Text(root, "title") ?? string.Empty,
            new StartInputs([.. ArrayProperty(root, "inputs").Select(input => new StartInput(
                new PortName(Text(input, "port") ?? string.Empty),
                Text(input, "text") ?? string.Empty))]),
            FlowOf(Object(root, "view")),
            Enum.TryParse(Text(root, "state"), true, out TaskState state) ? state : TaskState.Running,
            Int(root, "liveExecutions"),
            [.. ArrayProperty(root, "records").Select(RecordOf)],
            Time(root, "createdAt"),
            Time(root, "lastActivityAt"))
        {
            Pending = [.. ArrayProperty(root, "pendingSteps").Select(item => new PendingStepView(
                Text(item, "path") ?? string.Empty,
                Enum.TryParse(Text(item, "kind"), true, out PendingStepKind kind) ? kind : PendingStepKind.Input,
                NullableText(item, "question")))],
            Executions = [.. ArrayProperty(root, "executions").Select(ExecutionOf)],
            StartTexts = root.TryGetProperty("startTexts", out JsonElement texts) && texts.ValueKind == JsonValueKind.Object
                ? new FlowTexts(texts.EnumerateObject().ToDictionary(p => new PortName(p.Name), p => p.Value.GetString() ?? string.Empty))
                : null,
        };
        return task;
    }

    private static ProcessRecordEntry RecordOf(JsonElement root) =>
        new(
            Time(root, "at"),
            Enum.TryParse(Text(root, "level"), true, out ProcessRecordLevel level) ? level : ProcessRecordLevel.Information,
            Text(root, "format") ?? string.Empty,
            Text(root, "label") ?? string.Empty,
            Text(root, "text") ?? string.Empty,
            Text(root, "payload") ?? string.Empty,
            Long(root, "execution") is { } execution ? new ExecutionId(checked((int)execution)) : null);

    private static FlowView FlowOf(JsonElement root) =>
        new(
            Text(root, "name") ?? string.Empty,
            Text(root, "kind") ?? string.Empty,
            NullableText(root, "description"),
            [.. ArrayProperty(root, "startPorts").Select(PortOf)],
            [.. ArrayProperty(root, "steps").Select(StepOf)],
            [.. ArrayProperty(root, "groups").Select(GroupOf)],
            new FlowImplementation(Text(root, "implementation") ?? string.Empty))
        {
            Attributes = [.. ArrayProperty(root, "attributes").Select(AttributeOf)],
        };

    private static FlowTemplateView FlowTemplateOf(JsonElement root) =>
        new(
            Text(root, "name") ?? string.Empty,
            NullableText(root, "description"),
            [.. ArrayProperty(root, "startPorts").Select(StartPortOf)],
            [.. ArrayProperty(root, "steps").Select(StepOf)],
            [.. ArrayProperty(root, "groups").Select(GroupOf)],
            new FlowImplementation(Text(root, "implementation") ?? string.Empty))
        {
            Kind = Text(root, "kind") ?? string.Empty,
            Engine = NullableText(root, "engine"),
            Attributes = [.. ArrayProperty(root, "attributes").Select(AttributeOf)],
        };

    private static FlowStartPortView StartPortOf(JsonElement root) =>
        new(
            Text(root, "name") ?? string.Empty,
            Text(root, "kind") ?? string.Empty,
            NullableText(root, "description"),
            NullableText(root, "default"),
            NullableText(root, "value"),
            Enum.TryParse(Text(root, "inputKind"), true, out FlowStartKind kind) ? kind : FlowStartKind.Content,
            NullableText(root, "hostInput"))
        {
            Constant = Bool(root, "constant"),
        };

    private static FlowPortView PortOf(JsonElement root) =>
        new(
            Text(root, "name") ?? string.Empty,
            Text(root, "kind") ?? string.Empty,
            NullableText(root, "text"),
            Bool(root, "fires"))
        {
            Constant = Bool(root, "constant"),
            Static = Bool(root, "static"),
        };

    private static FlowStepView StepOf(JsonElement root) =>
        new(
            Text(root, "path") ?? string.Empty,
            Text(root, "label") ?? string.Empty,
            Text(root, "kind") ?? string.Empty,
            Enum.TryParse(Text(root, "state"), true, out FlowItemState state) ? state : FlowItemState.Pending,
            [.. ArrayProperty(root, "inputs").Select(PortOf)],
            [.. ArrayProperty(root, "outputs").Select(PortOf)],
            [.. ArrayProperty(root, "executions").Select(FlowExecutionOf)],
            Int(root, "maxExecutions"),
            new ExecutorIdentity(Text(root, "executor") ?? string.Empty))
        {
            GroupPath = NullableText(root, "groupPath"),
            Instance = Text(root, "instance") ?? "root",
            ExecutionCount = Int(root, "executionCount"),
            CanRestore = Bool(root, "canRestore"),
            Block = NullableText(root, "block"),
            Model = NullableText(root, "model"),
            Attributes = [.. ArrayProperty(root, "attributes").Select(AttributeOf)],
            SourceBindings = [.. ArrayProperty(root, "sourceBindings").Select(binding => new FlowSourceBinding(
                [.. ArrayProperty(binding, "links").Select(link => new FlowSourceLink(
                    Text(link, "input") ?? string.Empty,
                    Text(link, "source") ?? string.Empty))]))],
        };

    private static FlowExecutionView FlowExecutionOf(JsonElement root) =>
        new(
            Int(root, "id"),
            Enum.TryParse(Text(root, "state"), true, out ExecutionState state) ? state : ExecutionState.Queued,
            NullableText(root, "progress"),
            [.. ArrayProperty(root, "outputs").Select(PortOf)])
        {
            Round = Int(root, "round"),
            Instance = Text(root, "instance") ?? "root",
            CreatedAt = Time(root, "createdAt"),
            StartedAt = NullableTime(root, "startedAt"),
            FinishedAt = NullableTime(root, "finishedAt"),
            ContinuedFrom = Long(root, "continuedFrom") is { } value ? checked((int)value) : null,
            Failures = [.. ArrayProperty(root, "failures").Select(item => new ExecutionFailure(
                Text(item, "code") ?? string.Empty,
                Text(item, "message") ?? string.Empty))],
        };

    private static FlowGroupView GroupOf(JsonElement root) =>
        new(
            Text(root, "path") ?? string.Empty,
            Text(root, "label") ?? string.Empty,
            Strings(root, "members"))
        {
            ParentGroupPath = NullableText(root, "parentGroupPath"),
            State = Enum.TryParse(Text(root, "state"), true, out FlowItemState state) ? state : FlowItemState.Pending,
            TypeName = NullableText(root, "typeName"),
            Instance = Text(root, "instance") ?? "root",
            Instances = Strings(root, "instances"),
            MaxExecutions = Int(root, "maxExecutions"),
            PublicationCount = Int(root, "publicationCount"),
            Inputs = [.. ArrayProperty(root, "inputs").Select(PortOf)],
            Outputs = [.. ArrayProperty(root, "outputs").Select(PortOf)],
        };

    private static FlowAttributeView AttributeOf(JsonElement root) =>
        new(Text(root, "name") ?? string.Empty, Text(root, "value") ?? string.Empty);

    private static SessionView SessionOf(JsonElement root) =>
        new(
            new TaskId(Text(root, "id") ?? string.Empty),
            Text(root, "title") ?? string.Empty,
            Text(root, "model") ?? string.Empty,
            Text(root, "language") ?? string.Empty,
            Text(root, "modeKey") ?? string.Empty,
            Text(root, "modeLabel") ?? string.Empty,
            Text(root, "tools") ?? string.Empty,
            Enum.TryParse(Text(root, "state"), true, out TaskState state) ? state : TaskState.Running,
            Bool(root, "busy"),
            Int(root, "rounds"),
            Time(root, "createdAt"),
            Time(root, "lastActivityAt"));

    private static DialogueHistoryView HistoryOf(JsonElement root)
    {
        List<DialogueMessageView> messages = [];
        foreach (JsonElement item in ArrayProperty(root, "messages"))
        {
            List<DialoguePartView> parts = [];
            foreach (JsonElement part in ArrayProperty(item, "parts"))
            {
                parts.Add((Text(part, "kind")) switch
                {
                    "text" => new DialoguePartView.Text(Text(part, "content") ?? string.Empty),
                    "reasoning" => new DialoguePartView.Reasoning(Text(part, "content") ?? string.Empty),
                    "toolCall" => new DialoguePartView.ToolCall(
                        Text(part, "name") ?? string.Empty,
                        Text(part, "arguments") ?? string.Empty,
                        Text(part, "result") ?? string.Empty,
                        Bool(part, "failed")),
                    "toolResult" => new DialoguePartView.ToolResult(
                        Text(part, "content") ?? string.Empty,
                        Bool(part, "failed")),
                    _ => throw new JsonException("未知会话消息段。"),
                });
            }

            messages.Add(new DialogueMessageView(Bool(item, "fromUser"), parts));
        }

        return new DialogueHistoryView(
            messages,
            [.. ArrayProperty(root, "tail").Select(item => new DialogueTailView(
                Text(item, "input") ?? string.Empty,
                Enum.TryParse(Text(item, "state"), true, out ExecutionState state) ? state : ExecutionState.Queued,
                Strings(item, "failures")))],
            ErrorArray(root, "errors"));
    }

    private static CatalogView CatalogOf(JsonElement root) =>
        new(
            [.. ArrayProperty(root, "providers").Select(item => new ProviderEntry(
                Text(item, "name") ?? string.Empty,
                Text(item, "endpoint") ?? string.Empty,
                Bool(item, "placeholderCredential")))],
            [.. ArrayProperty(root, "models").Select(item => new ModelEntry(
                Text(item, "name") ?? string.Empty,
                Text(item, "provider") ?? string.Empty,
                Text(item, "providerModel") ?? string.Empty,
                Bool(item, "selected")))],
            NullableText(root, "currentModel"));

    private static ExecutionSnapshot ExecutionOf(JsonElement root)
    {
        JsonElement outputs = Object(root, "outputs");
        ExecutionOutputCache cache = ExecutionOutputCache.Empty
            .WriteTo(ExecutionOutputOrigin.Contract, [.. ArrayProperty(outputs, "contract").Select(OutputValueOf)])
            .WriteTo(ExecutionOutputOrigin.Executor, [.. ArrayProperty(outputs, "executor").Select(OutputValueOf)]);
        return new ExecutionSnapshot(
            new ExecutionId(Int(root, "id")),
            RequestOf(root, root),
            Enum.TryParse(Text(root, "state"), true, out ExecutionState state) ? state : ExecutionState.Queued,
            Text(root, "progress") ?? string.Empty,
            Time(root, "createdAt"),
            NullableTime(root, "startedAt"),
            NullableTime(root, "finishedAt"),
            [.. ArrayProperty(root, "failures").Select(item => new ExecutionFailure(
                Text(item, "code") ?? string.Empty,
                Text(item, "message") ?? string.Empty,
                item.TryGetProperty("metadata", out JsonElement metadata) && metadata.ValueKind == JsonValueKind.Object
                    ? metadata.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? string.Empty)
                    : null))],
            new ExecutionUsage(
                Int(root, "requestCount"),
                Int(root, "requestsWithoutUsage"),
                new TokenUsage(
                    Long(root, "tokens.input"),
                    Long(root, "tokens.output"),
                    Long(root, "tokens.total"),
                    Long(root, "tokens.cachedInput"),
                    Long(root, "tokens.reasoning")))
            {
                ContextTokens = Long(root, "contextTokens"),
            },
            new ExecutionOutputState(cache),
            ReportOf(Object(root, "report")),
            Long(root, "continuedFrom") is { } continued ? new ExecutionId(checked((int)continued)) : null);
    }

    private static ExecutionRequest RequestOf(JsonElement root, JsonElement request) =>
        new(
            new ExecutionOwnerId(Text(request, "owner") ?? string.Empty),
            new ExecutionStepId(Text(request, "step") ?? string.Empty),
            new ExecutorIdentity(Text(request, "executor") ?? string.Empty),
            [.. ArrayProperty(root, "inputPorts").Select(item => new ExecutionInputPort(
                new PortName(Text(item, "name") ?? string.Empty),
                Enum.TryParse(Text(item, "kind"), true, out ExecutionPortKind kind) ? kind : ExecutionPortKind.Text,
                Bool(item, "required"),
                NullableText(item, "defaultText"),
                NullableText(item, "description")))],
            [.. ArrayProperty(root, "inputs").Select(item => new ExecutionInputValue(
                new PortName(Text(item, "port") ?? string.Empty),
                Text(item, "text") ?? string.Empty,
                NullableText(item, "source"),
                NullableText(item, "sourceKey"))
            {
                Parts = [.. ArrayProperty(item, "parts").Select(part => new ExecutionValuePart(
                    Text(part, "text") ?? string.Empty,
                    NullableText(part, "source"),
                    NullableText(part, "sourceKey")))],
            })],
            [.. ArrayProperty(root, "outputPorts").Select(item => new ExecutionOutputPort(
                new PortName(Text(item, "name") ?? string.Empty),
                Enum.TryParse(Text(item, "kind"), true, out ExecutionPortKind kind) ? kind : ExecutionPortKind.Text,
                Bool(item, "required"),
                Bool(item, "carriesTrigger"),
                NullableText(item, "description"))
            {
                Origin = Enum.TryParse(Text(item, "origin"), true, out ExecutionOutputOrigin origin)
                    ? origin
                    : ExecutionOutputOrigin.Contract,
            })]);

    private static ExecutionOutputValue OutputValueOf(JsonElement item) =>
        new(
            new PortName(Text(item, "port") ?? string.Empty),
            NullableText(item, "text"),
            Bool(item, "fires"))
        {
            Parts = [.. ArrayProperty(item, "parts").Select(part => new ExecutionValuePart(
                Text(part, "text") ?? string.Empty,
                NullableText(part, "source"),
                NullableText(part, "sourceKey")))],
        };

    private static ExecutionReportView ReportOf(JsonElement root)
    {
        if (root.TryGetProperty("error", out JsonElement error) && error.ValueKind == JsonValueKind.String)
        {
            return ExecutionReportView.Failed(ErrorArray(root, "errors"));
        }

        List<ExecutionReportField> fields = [];
        foreach (JsonElement item in ArrayProperty(root, "fields"))
        {
            fields.Add(new ExecutionReportField(
                Text(item, "key") ?? string.Empty,
                ReportValueOf(item)));
        }

        return ExecutionReportView.Of(new ExecutionReportData(
            new ExecutorIdentity(Text(root, "executor") ?? string.Empty),
            Text(root, "kind") ?? string.Empty,
            Enum.TryParse(Text(root, "phase"), true, out ExecutionReportPhase phase)
                ? phase
                : ExecutionReportPhase.Started,
            fields,
            NullableText(root, "detail")));
    }

    private static ExecutionReportValue ReportValueOf(JsonElement item) =>
        (Text(item, "type")) switch
        {
            "text" => new ExecutionReportValue.Text(NullableText(item, "text")),
            "flag" => new ExecutionReportValue.Flag(Bool(item, "flag")),
            "count" => new ExecutionReportValue.Count(Long(item, "count")),
            "elapsed" => new ExecutionReportValue.Elapsed(Double(item, "elapsedMs") is { } ms ? TimeSpan.FromMilliseconds(ms) : null),
            "requests" => new ExecutionReportValue.Requests(Int(item, "requests"), Int(item, "withoutUsage")),
            "tokens" => new ExecutionReportValue.Tokens(
                Long(item, "input"),
                Long(item, "output"),
                Long(item, "total"),
                Long(item, "cachedInput"),
                Long(item, "reasoning")),
            "context" => new ExecutionReportValue.Context(Long(item, "context")),
            "texts" => new ExecutionReportValue.Texts(Strings(item, "texts")),
            _ => throw new JsonException("未知执行报告取值类型。"),
        };

    private static ChangeEffectView EffectOf(JsonElement root) =>
        new(
            Bool(root, "requiresRestart"),
            Bool(root, "invalidatesHistory"),
            Bool(root, "affectsNewDialogueSessions"));

    private static IReadOnlyList<JsonElement> Array(JsonElement root) =>
        root.ValueKind == JsonValueKind.Array ? [.. root.EnumerateArray()] : throw new JsonException("应答不是数组。");

    private static JsonElement.ArrayEnumerator ArrayProperty(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : default;

    private static JsonElement Object(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Object
            ? value
            : throw new JsonException($"缺少对象 {name}。");

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? NullableText(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null
            ? value.GetString()
            : null;

    private static bool Bool(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    private static int Int(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
            ? value.GetInt32()
            : 0;

    private static long? Long(JsonElement root, string name)
    {
        JsonElement target = Resolve(root, name);

        return target.ValueKind == JsonValueKind.Number ? target.GetInt64() : null;
    }

    private static double? Double(JsonElement root, string name)
    {
        JsonElement target = Resolve(root, name);

        return target.ValueKind == JsonValueKind.Number ? target.GetDouble() : null;
    }

    private static JsonElement Resolve(JsonElement root, string name)
    {
        JsonElement target = root;
        foreach (string segment in name.Split('.'))
        {
            if (!target.TryGetProperty(segment, out target))
            {
                return default;
            }
        }

        return target;
    }

    private static DateTimeOffset Time(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetDateTimeOffset()
            : DateTimeOffset.UnixEpoch;

    private static DateTimeOffset? NullableTime(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetDateTimeOffset()
            : null;

    private static DateTimeOffset? NumberTime(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
            ? DateTimeOffset.FromUnixTimeMilliseconds(value.GetInt64())
            : null;

    private static IReadOnlyList<string> Strings(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(item => item.GetString() ?? string.Empty)]
            : [];

    private static Error[] ErrorArray(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(item =>
            {
                string code = Text(item, "code") ?? ProtocolErrorCodes.Format;
                string description = Text(item, "description") ?? string.Empty;
                string? kind = Text(item, "type");
                return kind is { Length: > 0 } && Enum.TryParse(kind, ignoreCase: true, out ErrorType type)
                    ? Error.Custom((int)type, code, description, null)
                    : Error.Failure(code, description);
            })]
            : [];
}
