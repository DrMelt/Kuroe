using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Host.Composition.Configuration;
using Kuroe.Host.Platform.Configuration;

namespace Kuroe.Console;

/// <summary>设置端口的实现：各节各设置项与按路径写入删除都委托宿主既有的配置服务，
/// 值解析、校验与改动影响都由库判定，可写判定取库给出的路径规则。只在会话装配处接线。</summary>
/// <param name="settings">宿主的配置服务。</param>
internal sealed class TuiSettingsPort(SettingsProvider settings) : ISettingsPort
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
    public ErrorOr<ChangeEffectView> Set(string path, string value)
    {
        ErrorOr<SettingsEffect> written = settings.Set(path, value);

        return written.IsError ? written.ErrorsOrEmptyList : Effect(written.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<ChangeEffectView> Clear(string path)
    {
        ErrorOr<SettingsEffect> cleared = settings.Clear(path);

        return cleared.IsError ? cleared.ErrorsOrEmptyList : Effect(cleared.Value);
    }

    /// <summary>改动影响转视图。</summary>
    private static ChangeEffectView Effect(SettingsEffect effect) =>
        new(effect.RequiresRestart, effect.InvalidatesHistory, effect.AffectsNewDialogueSessions);
}