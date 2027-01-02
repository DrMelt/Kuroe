using System.Text.Json;
using ApiHub.Contract.Models;
using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Composition.Pending;
using Kuroe.Host.FlowIntegration.Library;
using Kuroe.Kernel.Control.Contract;
using App = Kuroe.Application.Model;

namespace Kuroe.Application;

/// <summary>等待型节点交付端口的实现。</summary>
internal sealed class ApplicationPendingDelivery(PendingService pendings) : IPendingDelivery
{
    /// <inheritdoc/>
    public ErrorOr<Success> Answer(TaskId task, string nodePath, string answer) =>
        pendings.Answer(
            new Kernel.TaskModel.Contract.TaskId(task.Value),
            nodePath.Length == 0 ? null : nodePath,
            answer);

    /// <inheritdoc/>
    public ErrorOr<Success> Approve(TaskId task) =>
        pendings.Approve(new Kernel.TaskModel.Contract.TaskId(task.Value));
}

/// <summary>任务动作端口的实现。</summary>
internal sealed class ApplicationTaskActions(ITaskControl tasks, SnapshotMapper mapper) : ITaskActionPort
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

    /// <summary>把代码接口的开始输入映射为核心任务输入。</summary>
    internal static Kernel.TaskModel.Contract.StartInputs ToCore(StartInputs inputs) =>
        new([.. inputs.Values.Select(input => new Kernel.TaskModel.Contract.StartInput(
            new Kernel.TaskModel.Contract.PortName(input.Port.Value),
            input.Text))]);
}

/// <summary>流程模板目录的只读实现。</summary>
internal sealed class ApplicationFlowTemplates(IFlowTemplateCatalog templates) : IFlowTemplates
{
    /// <inheritdoc/>
    public IReadOnlyList<FlowTemplateView> All() => [.. templates.All().Select(SnapshotMapper.Template)];
}

/// <summary>流程库端口的实现。</summary>
internal sealed class ApplicationFlowLibrary(IFlowLibrary library) : IFlowLibraryPort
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

/// <summary>工具目录端口的实现：静态工具条目来自工具集，可写前缀来自已配置的 MCP 服务。</summary>
internal sealed class ApplicationToolCatalog(
    ToolSet tools,
    IReadOnlyList<ConfiguredTool> configured,
    IReadOnlyList<McpServerDefinition> mcpServers) : IToolCatalog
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

    /// <inheritdoc/>
    public IReadOnlyList<string> Prefixes() =>
        [.. mcpServers.Select(server => $"mcp/{server.Name}")];

    /// <summary>参数表的展示：列表参数加 []，必填参数加 *，参数之间用、分隔。</summary>
    internal static string Labels(JsonElement schema)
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
internal sealed class ApplicationCatalogPort(CatalogService catalog, ModelService models) : ICatalogPort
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
internal sealed class ApplicationSettingsPort(SettingsProvider settings) : ISettingsPort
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
                entry.ValueHint,
                !SettingsProvider.ResolvePath(entry.Path).IsError))])),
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
