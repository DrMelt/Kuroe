using System.Net;
using ApiHub.Contract.Models;
using System.Text.Json;
using System.Text.Json.Nodes;
using ErrorOr;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Host.Composition.Configuration.Model;
using FileSystem.Contract;
using Kuroe.Host.Platform.Configuration;

namespace Kuroe.Host.Composition.Configuration;

/// <summary>偏好配置的唯一生效点：绑定用户层节点树、校验改动、替换当前快照。凭据不在这里，见 <see cref="CatalogModel.CatalogService"/>。</summary>
public sealed class SettingsProvider : ISettingsView
{
    private readonly KuroePaths _paths;
    private readonly UserSettingsStore _store;

    private SettingsProvider(KuroePaths paths, UserSettingsStore store, KuroeSettings current)
    {
        _paths = paths;
        _store = store;
        Current = current;
    }

    /// <summary>当前生效的配置。呈现由 <see cref="Sections"/> 给出，改动只经 Set 与 Clear。</summary>
    internal KuroeSettings Current { get; private set; }

    /// <summary>用户层偏好文件的绝对路径。</summary>
    public string UserSettingsFile => _paths.UserSettingsFile;

    /// <summary>内置助手的回复语言，新会话建立时读取。</summary>
    public string AssistantLanguage => Current.Assistant.Language;

    /// <summary>规范化用户层并绑定校验，失败时一次给出全部错误。装配统一由 AddKuroeComposition 完成。</summary>
    /// <param name="paths">工作目录及其下的配置路径。</param>
    /// <param name="files">文件访问实现。</param>
    /// <param name="applyProxy">把代理写入进程默认的动作，未给出时写入进程级默认代理。</param>
    internal static ErrorOr<SettingsProvider> Create(
        KuroePaths paths,
        IWorkspaceFiles files,
        Action<IWebProxy>? applyProxy = null)
    {
        UserSettingsStore store;
        try
        {
            store = new UserSettingsStore(paths.UserSettingsFile, files);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return [SettingsErrors.UserFile(paths.UserSettingsFile, ex.Message)];
        }

        ErrorOr<JsonObject> normalized = KuroeSettings.Normalize(store.Snapshot());
        if (normalized.IsError)
        {
            return normalized.ErrorsOrEmptyList;
        }

        ErrorOr<KuroeSettings> bound = KuroeSettings.From(normalized.Value);
        if (bound.IsError)
        {
            return bound.ErrorsOrEmptyList;
        }

        bound.Value.Network.Apply(applyProxy ?? NetworkSettings.WriteProcessDefault);
        store.Adopt(normalized.Value);

        return new SettingsProvider(paths, store, bound.Value);
    }

    /// <summary>写入该设置并立即生效。值先按 JSON 字面量解析，不是合法 JSON 时按字符串写入，写成 JSON null 时拒绝。
    /// 路径无效或校验失败时返回错误，文件不变。</summary>
    public ErrorOr<SettingsEffect> Set(string path, string value)
    {
        JsonNode? parsed = ParseValue(value);

        return parsed is null
            ? [SettingsErrors.NullValue()]
            : WithResolved(path, (root, resolved) => UserSettingsStore.SetValue(root, resolved, parsed));
    }

    /// <summary>删除用户层中该路径的项。路径无效或校验失败时返回错误，文件不变。</summary>
    public ErrorOr<SettingsEffect> Clear(string path) =>
        WithResolved(path, UserSettingsStore.RemoveValue);

    /// <summary>各配置节各设置项的生效值与来源。</summary>
    public IReadOnlyList<SettingSection> Sections => Current.Sections(_store);

    /// <summary>读取用户层中该路径的设置，未设置时返回 null。路径须是 <see cref="ResolvePath"/> 给出的规范路径。</summary>
    public string? TryGetUserValue(string path) => _store.TryGetValue(path);

    /// <summary>把用户输入的路径解析为规范路径，读写与查询共用同一套路径规则。未定义的路径返回错误；
    /// 模型选择归 <see cref="CatalogModel.ModelService"/>，按路径写入一律拒绝。</summary>
    public static ErrorOr<string> ResolvePath(string path)
    {
        ErrorOr<string> resolved = KuroeSettings.ResolvePath(path);
        if (resolved.IsError)
        {
            return resolved;
        }

        return resolved.Value == RuntimeSettings.ModelPath
            ? [SettingsErrors.ModelPath()]
            : resolved.Value;
    }

    /// <summary>写入或清除模型选择，注册状态的校验由 <see cref="CatalogModel.ModelService"/> 负责，因此不经 <see cref="ResolvePath"/>。</summary>
    internal ErrorOr<SettingsEffect> SetModel(ModelName? model) => model is null
        ? Apply(root => UserSettingsStore.RemoveValue(root, RuntimeSettings.ModelPath))
        : Apply(root => UserSettingsStore.SetValue(root, RuntimeSettings.ModelPath, JsonValue.Create(model.Value)));

    private ErrorOr<SettingsEffect> WithResolved(string path, Action<JsonObject, string> mutate)
    {
        ErrorOr<string> resolved = ResolvePath(path);

        return resolved.IsError
            ? resolved.ErrorsOrEmptyList
            : Apply(root => mutate(root, resolved.Value));
    }

    /// <summary>值文本转节点，不是合法 JSON 时按字符串处理。</summary>
    private static JsonNode? ParseValue(string value)
    {
        try
        {
            return JsonNode.Parse(value);
        }
        catch (JsonException)
        {
            return JsonValue.Create(value);
        }
    }

    /// <summary>改动用户层并立即生效，成功时给出该改动的影响。校验失败时返回错误，文件不变。</summary>
    private ErrorOr<SettingsEffect> Apply(Action<JsonObject> mutate)
    {
        RuntimeSettings before = Current.Runtime;
        AssistantSettings beforeAssistant = Current.Assistant;
        NetworkSettings beforeNetwork = Current.Network;

        JsonObject candidate = _store.Snapshot();
        try
        {
            mutate(candidate);
        }
        catch (InvalidOperationException ex)
        {
            return [SettingsErrors.Path(ex.Message)];
        }

        ErrorOr<KuroeSettings> next = KuroeSettings.From(candidate);
        if (next.IsError)
        {
            List<Error> errors = [SettingsErrors.Invalid()];
            errors.AddRange(next.ErrorsOrEmptyList);

            return errors;
        }

        try
        {
            _store.Commit(candidate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [SettingsErrors.Write(_paths.UserSettingsFile, ex.Message)];
        }

        Current = next.Value;
        RuntimeSettings after = Current.Runtime;
        AssistantSettings afterAssistant = Current.Assistant;
        NetworkSettings afterNetwork = Current.Network;

        return new SettingsEffect(
            after.RequiresRestart(before) || afterNetwork.RequiresRestart(beforeNetwork),
            after.InvalidatesHistory(before),
            afterAssistant.AffectsNewDialogueSessions(beforeAssistant));
    }
}
