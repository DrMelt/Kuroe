using System.Text.Json;
using ApiHub.Contract.Models;
using Kuroe.Host.Ability.Runner.Llm;
using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Pending;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Kernel.Control.Contract;
using CoreRecordChange = Kuroe.Kernel.TaskModel.Presentation.Contract.ProcessRecordChange;
using App = Kuroe.Application.Contract;

namespace Kuroe.Application;

/// <summary>等待型节点交付端口的实现。</summary>
public sealed class ApplicationPendingDelivery(PendingService pendings) : IPendingDelivery
{
    /// <inheritdoc/>
    public IReadOnlyList<Error> Answer(TaskId task, string nodePath, string answer) =>
        Errors(pendings.Answer(new Kernel.TaskModel.Contract.TaskId(task.Value), nodePath, answer));

    /// <inheritdoc/>
    public IReadOnlyList<Error> Approve(TaskId task) => Errors(pendings.Approve(new Kernel.TaskModel.Contract.TaskId(task.Value)));

    private static List<Error> Errors(ErrorOr<Success> result) =>
        result.IsError ? result.ErrorsOrEmptyList : [];
}

/// <summary>任务动作端口的实现。</summary>
public sealed class ApplicationTaskActions(ITaskControl tasks, SnapshotMapper mapper) : ITaskActionPort
{
    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> Submit(FlowTemplateView flow, StartInputs inputs)
    {
        if (flow.Implementation.Value.Length == 0)
        {
            return Error.Validation(Kernel.TaskModel.Contract.FlowErrorCodes.FlowAssembly, $"流程 {flow.Name} 没有实现标识，不能提交。");
        }

        ErrorOr<Kernel.TaskModel.Presentation.Contract.TaskSnapshot> submitted = tasks.Submit(
            ToCore(inputs),
            new Kernel.TaskModel.Contract.FlowName(flow.Name),
            new Kernel.TaskModel.Contract.FlowImplementation(flow.Implementation.Value),
            null);

        return submitted.IsError ? submitted.ErrorsOrEmptyList : mapper.Task(submitted.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Pause(TaskId task) => tasks.Pause(new Kernel.TaskModel.Contract.TaskId(task.Value));

    /// <inheritdoc/>
    public ErrorOr<Success> ResumeTask(TaskId task) => tasks.ResumeTask(new Kernel.TaskModel.Contract.TaskId(task.Value));

    /// <inheritdoc/>
    public ErrorOr<Success> StopTask(TaskId task) => tasks.StopTask(new Kernel.TaskModel.Contract.TaskId(task.Value));

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId task, string title) => tasks.Rename(new Kernel.TaskModel.Contract.TaskId(task.Value), title);

    /// <inheritdoc/>
    public ErrorOr<IReadOnlyList<TaskId>> ClearSettled()
    {
        ErrorOr<IReadOnlyList<Kernel.TaskModel.Contract.TaskId>> cleared = tasks.ClearSettled();

        return cleared.IsError
            ? cleared.ErrorsOrEmptyList
            : cleared.Value.Select(SnapshotMapper.TaskId).ToList();
    }

    /// <inheritdoc/>
    public ErrorOr<Success> StopExecution(ExecutionId execution) =>
        tasks.StopExecution(new Kernel.Execution.Contract.Identity.ExecutionId(execution.Value));

    public static Kernel.TaskModel.Contract.StartInputs ToCore(StartInputs inputs) =>
        new([.. inputs.Values.Select(input => new Kernel.TaskModel.Contract.StartInput(
            new Kernel.TaskModel.Contract.PortName(input.Port.Value),
            input.Text))]);
}

/// <summary>流程模板目录的只读实现。</summary>
public sealed class ApplicationFlowTemplates(IFlowTemplateCatalog templates) : IFlowTemplates
{
    /// <inheritdoc/>
    public IReadOnlyList<FlowTemplateView> All() => [.. templates.All().Select(SnapshotMapper.Template)];
}

/// <summary>流程库端口的实现。</summary>
public sealed class ApplicationFlowLibrary(IFlowLibrary library) : IFlowLibraryPort
{
    /// <inheritdoc/>
    public ErrorOr<FlowImportView> Import(string source)
    {
        ErrorOr<FlowImport> imported = library.Import(source);

        return imported.IsError
            ? imported.ErrorsOrEmptyList
            : new App.FlowImportView(
                imported.Value.Target,
                imported.Value.Flows.Count,
                imported.Value.Nodes.Count,
                imported.Value.Notes);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Reload() => library.Reload();
}

/// <summary>工具目录端口的实现。</summary>
public sealed class ApplicationToolCatalog(
    ToolSet tools,
    IReadOnlyList<ConfiguredTool> configured) : IToolCatalog
{
    /// <inheritdoc/>
    public IReadOnlyList<ToolCatalogEntry> All() =>
    [
        .. tools.Definitions.Select(definition => new ToolCatalogEntry(
            definition.Path.Value,
            definition.Path.Name.Value,
            definition.Description,
            Labels(definition.InputSchema.Json),
            configured.FirstOrDefault(tool => tool.Definition.Path == definition.Path)?.Configuration)),
    ];

    /// <summary>参数表的展示：列表参数加 []，必填参数加 *，参数之间用、分隔。</summary>
    public static string Labels(JsonElement schema)
    {
        if (!schema.TryGetProperty("properties", out JsonElement properties))
        {
            return string.Empty;
        }

        HashSet<string> required = schema.TryGetProperty("required", out JsonElement requiredElement)
            ? [.. requiredElement.EnumerateArray().Select(name => name.GetString() ?? string.Empty)]
            : [];

        return string.Join(
            "、",
            properties.EnumerateObject().Select(property =>
                property.Name
                + (property.Value.TryGetProperty("type", out JsonElement type)
                    && type.ValueKind == JsonValueKind.String
                    && type.GetString() == "array"
                        ? "[]"
                        : string.Empty)
                + (required.Contains(property.Name) ? "*" : string.Empty)));
    }
}

/// <summary>目录端口的实现。</summary>
public sealed class ApplicationCatalogPort(CatalogService catalog, ModelService models) : ICatalogPort
{
    /// <inheritdoc/>
    public CatalogView Read()
    {
        CatalogContents contents = catalog.Snapshot();

        return new CatalogView(
            [.. contents.Providers.Select(provider => new ProviderEntry(
                provider.ProviderName.Value,
                provider.BaseAddress.Address.ToString(),
                CatalogService.IsPlaceholder(provider.ApiKey)))],
            [.. contents.Models.Select(model => new ModelEntry(
                model.ModelName.Value,
                model.ProviderName.Value,
                model.ProviderModelName.Value,
                model.ModelName.Equals(models.Current)))],
            models.Current?.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> AddProvider(string name, string endpoint, string credential) =>
        catalog.AddProvider(name, endpoint, credential);

    /// <inheritdoc/>
    public ErrorOr<Success> SetProviderKey(string provider, string credential) =>
        catalog.SetProviderKey(provider, credential);

    /// <inheritdoc/>
    public ErrorOr<Success> RemoveProvider(string provider) => catalog.RemoveProvider(provider);

    /// <inheritdoc/>
    public ErrorOr<Success> AddModel(string model, string provider, string providerModel) =>
        catalog.AddModel(model, provider, providerModel);

    /// <inheritdoc/>
    public ErrorOr<ModelSelectionView> SelectModel(string model)
    {
        ErrorOr<ModelName> name = ModelName.Create(model);
        if (name.IsError)
        {
            return name.ErrorsOrEmptyList;
        }

        ErrorOr<Host.Platform.CatalogModel.ModelSelection> selected = models.Select(name.Value);

        return selected.IsError
            ? selected.ErrorsOrEmptyList
            : new App.ModelSelectionView(selected.Value.Changed, Effect(selected.Value.Effect));
    }

    /// <inheritdoc/>
    public ErrorOr<ModelSelectionView> UnselectModel()
    {
        ErrorOr<Host.Platform.CatalogModel.ModelSelection> unselected = models.Unselect();

        return unselected.IsError
            ? unselected.ErrorsOrEmptyList
            : new App.ModelSelectionView(unselected.Value.Changed, Effect(unselected.Value.Effect));
    }

    /// <inheritdoc/>
    public ErrorOr<ModelRemovalView> RemoveModel(string model)
    {
        ErrorOr<ModelName> name = ModelName.Create(model);
        if (name.IsError)
        {
            return name.ErrorsOrEmptyList;
        }

        ErrorOr<Host.Platform.CatalogModel.ModelRemoval> removed = models.Remove(name.Value);

        return removed.IsError
            ? removed.ErrorsOrEmptyList
            : new App.ModelRemovalView(Effect(removed.Value.Effect), removed.Value.Failures);
    }

    /// <inheritdoc/>
    public ErrorOr<string> Export(string target) => catalog.Export(target);

    /// <inheritdoc/>
    public ErrorOr<CatalogImportView> Import(string source)
    {
        ErrorOr<Host.Platform.CatalogModel.CatalogMerge> imported = catalog.Import(source);

        return imported.IsError
            ? imported.ErrorsOrEmptyList
            : new App.CatalogImportView(
                imported.Value.Source,
                imported.Value.Notes,
                imported.Value.PlaceholderProviders);
    }

    private static ChangeEffectView Effect(Host.Platform.Configuration.SettingsEffect effect) =>
        new(effect.RequiresRestart, effect.InvalidatesHistory, effect.AffectsNewDialogueSessions);
}

/// <summary>设置端口的实现。</summary>
public sealed class ApplicationSettingsPort(SettingsProvider settings) : ISettingsPort
{
    /// <inheritdoc/>
    public string UserLayerFile => settings.UserSettingsFile;

    /// <inheritdoc/>
    public IReadOnlyList<SettingSectionView> Sections() =>
    [
        .. settings.Sections.Select(section => new SettingSectionView(
            section.Name,
            [.. section.Entries.Select(entry => new SettingEntryView(
                entry.Path,
                entry.Name,
                entry.Value,
                entry.FromUserLayer,
                entry.ValueHint))])),
    ];

    /// <inheritdoc/>
    public bool Editable(string path) => !SettingsProvider.ResolvePath(path).IsError;

    /// <inheritdoc/>
    public bool FromUserLayer(string path) => settings.TryGetUserValue(path) is not null;

    /// <inheritdoc/>
    public ErrorOr<ChangeEffectView> Change(string path, string value)
    {
        ErrorOr<Host.Platform.Configuration.SettingsEffect> written = settings.Set(path, value);

        return written.IsError ? written.ErrorsOrEmptyList : Effect(written.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<ChangeEffectView> Clear(string path)
    {
        ErrorOr<Host.Platform.Configuration.SettingsEffect> cleared = settings.Clear(path);

        return cleared.IsError ? cleared.ErrorsOrEmptyList : Effect(cleared.Value);
    }

    private static ChangeEffectView Effect(Host.Platform.Configuration.SettingsEffect effect) =>
        new(effect.RequiresRestart, effect.InvalidatesHistory, effect.AffectsNewDialogueSessions);
}

/// <summary>助手会话端口的实现：只转交宿主既有的会话能力。</summary>
public sealed class ApplicationAssistantSessions : IAssistantSessions
{
    private readonly DialogueHost _dialogue;

    public ApplicationAssistantSessions(DialogueHost dialogue)
    {
        _dialogue = dialogue;
        _dialogue.RecordChanged += OnRecordChanged;
    }

    /// <inheritdoc/>
    public SessionView? Active => _dialogue.Active is { } active ? View(active) : null;

    /// <inheritdoc/>
    public IReadOnlyList<SessionView> All() => [.. _dialogue.Sessions.Select(View)];

    /// <inheritdoc/>
    public IReadOnlyList<SessionModeView> Modes =>
        [.. DialogueMode.All.Select(mode => new SessionModeView(mode.Key, mode.DisplayName))];

    /// <inheritdoc/>
    public ErrorOr<SessionView> Create()
    {
        ErrorOr<DialogueSessionInfo> created = _dialogue.Create();

        return created.IsError ? created.ErrorsOrEmptyList : View(created.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> SwitchSession(TaskId id) => _dialogue.Select(new Kernel.TaskModel.Contract.TaskId(id.Value));

    /// <inheritdoc/>
    public ErrorOr<Success> ChangeMode(TaskId id, string modeKey) =>
        _dialogue.SelectMode(new Kernel.TaskModel.Contract.TaskId(id.Value), DialogueMode.Parse(modeKey));

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId id, string title) =>
        _dialogue.Rename(new Kernel.TaskModel.Contract.TaskId(id.Value), title);

    /// <inheritdoc/>
    public async Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id)
    {
        ErrorOr<DialogueHistory> read = await _dialogue
            .ReadHistoryAsync(new Kernel.TaskModel.Contract.TaskId(id.Value))
            .ConfigureAwait(false);

        return read.IsError ? read.ErrorsOrEmptyList : View(read.Value);
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> Send(TaskId id, string input) =>
        _dialogue.SendAsync(new Kernel.TaskModel.Contract.TaskId(id.Value), input);

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> DeleteAsync(TaskId id) =>
        _dialogue.DeleteAsync(new Kernel.TaskModel.Contract.TaskId(id.Value));

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged;

    /// <summary>任务记录变化转成中性的会话流式更新：只识别回复、思考与工具调用，其余格式与空内容不进入消息流。</summary>
    /// <param name="change">任务记录变化。</param>
    public static DialogueStreamUpdate? StreamUpdate(CoreRecordChange change)
    {
        if (change.Entry.Format == LlmRecordFormats.Reply)
        {
            return change.Delta.Length == 0
                ? null
                : new DialogueStreamUpdate.Reply(SnapshotMapper.TaskId(change.Task), change.Delta);
        }

        if (change.Entry.Format == LlmRecordFormats.Reasoning)
        {
            return change.Entry.Text.Length == 0
                ? null
                : new DialogueStreamUpdate.Block(
                    SnapshotMapper.TaskId(change.Task),
                    $"stream:reasoning:{change.Index}",
                    "reasoning",
                    change.Entry.Text,
                    (ProcessRecordLevel)change.Entry.Level);
        }

        if (change.Entry.Format == LlmRecordFormats.Tool && change.Added)
        {
            return change.Entry.Text.Length == 0
                ? null
                : new DialogueStreamUpdate.Block(
                    SnapshotMapper.TaskId(change.Task),
                    $"stream:tool:{change.Index}",
                    "tool",
                    change.Entry.Text,
                    (ProcessRecordLevel)change.Entry.Level);
        }

        return null;
    }

    private void OnRecordChanged(CoreRecordChange change)
    {
        if (StreamUpdate(change) is { } update)
        {
            StreamChanged?.Invoke(update);
        }
    }

    private static SessionView View(DialogueSessionInfo session) =>
        new(
            SnapshotMapper.TaskId(session.Id),
            session.Title,
            session.Model,
            session.Language,
            session.Mode.Key,
            session.Mode.DisplayName,
            (TaskState)session.State,
            session.Busy,
            session.Rounds,
            session.CreatedAt,
            session.LastActivityAt);

    private static DialogueHistoryView View(DialogueHistory history) =>
        new(
            Messages(history.Conversation),
            [.. history.Tail.Select(Tail)],
            history.Errors);

    public static List<DialogueMessageView> Messages(LlmConversation conversation)
    {
        List<(bool FromUser, List<LlmContentPart> Parts)> messages = [];
        foreach (LlmMessage message in conversation.Messages)
        {
            List<LlmContentPart> parts = VisibleParts(message.Parts);
            if (message.Role == LlmMessageRole.User)
            {
                if (parts.Count > 0)
                {
                    messages.Add((true, parts));
                }

                continue;
            }

            if (message.Role == LlmMessageRole.Assistant)
            {
                if (parts.Count > 0)
                {
                    messages.Add((false, parts));
                }

                continue;
            }

            if (message.Role == LlmMessageRole.Tool && parts.Count > 0)
            {
                if (messages.Count > 0 && !messages[^1].FromUser)
                {
                    messages[^1].Parts.AddRange(parts);
                }
                else
                {
                    messages.Add((false, parts));
                }
            }
        }

        return [.. messages.Select(message => new DialogueMessageView(message.FromUser, PartsOf(message.Parts)))];
    }

    private static List<LlmContentPart> VisibleParts(IReadOnlyList<LlmContentPart> parts)
    {
        List<LlmContentPart> visible = [];
        foreach (LlmContentPart part in parts)
        {
            if (part is LlmContentPart.Text { Content.Length: > 0 }
                or LlmContentPart.Reasoning { Content.Length: > 0 }
                or LlmContentPart.ToolCall
                or LlmContentPart.ToolResult)
            {
                visible.Add(part);
            }
        }

        return visible;
    }

    private static List<DialoguePartView> PartsOf(IReadOnlyList<LlmContentPart> parts)
    {
        Dictionary<string, string> results = new(StringComparer.Ordinal);
        HashSet<string> calls = new(StringComparer.Ordinal);
        foreach (LlmContentPart part in parts)
        {
            if (part is LlmContentPart.ToolCall call && call.CallId.Value.Length > 0)
            {
                calls.Add(call.CallId.Value);
            }
            else if (part is LlmContentPart.ToolResult result && result.CallId.Value.Length > 0)
            {
                results[result.CallId.Value] = results.TryGetValue(result.CallId.Value, out string? existing)
                    ? $"{existing}\n{result.Content}"
                    : result.Content;
            }
        }

        List<DialoguePartView> views = [];
        foreach (LlmContentPart part in parts)
        {
            switch (part)
            {
                case LlmContentPart.Text text:
                    views.Add(new DialoguePartView.Text(text.Content));
                    break;

                case LlmContentPart.Reasoning reasoning:
                    views.Add(new DialoguePartView.Reasoning(reasoning.Content));
                    break;

                case LlmContentPart.ToolCall call:
                    string paired = string.Empty;
                    if (call.CallId.Value.Length > 0)
                    {
                        results.Remove(call.CallId.Value, out string? found);
                        paired = found ?? string.Empty;
                    }

                    views.Add(new DialoguePartView.ToolCall(call.Name.Value, call.Arguments, paired));
                    break;

                case LlmContentPart.ToolResult result:
                    if (result.CallId.Value.Length > 0 && calls.Contains(result.CallId.Value))
                    {
                        break;
                    }

                    views.Add(new DialoguePartView.ToolResult(result.Content));
                    break;
            }
        }

        return views;
    }

    private static DialogueTailView Tail(Kernel.Execution.Contract.State.ExecutionSnapshot execution) =>
        new(
            execution.Request.Inputs.Count > 0 ? execution.Request.Inputs[0].Text : string.Empty,
            (ExecutionState)execution.State,
            [.. execution.Failures.Select(failure => failure.Message)]);
}
