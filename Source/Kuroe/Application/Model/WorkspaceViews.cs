using ErrorOr;

namespace Kuroe.Application.Model;

/// <summary>目录里的一个提供商。</summary>
public sealed record ProviderEntry(string Name, string Endpoint, bool PlaceholderCredential)
{
    /// <summary>凭据已设置且不是占位符。</summary>
    public bool CredentialSet => !PlaceholderCredential;
}

/// <summary>目录里的一个模型。</summary>
public sealed record ModelEntry(string Name, string Provider, string ProviderModel, bool Selected);

/// <summary>目录的只读视图。</summary>
public sealed record CatalogView(
    IReadOnlyList<ProviderEntry> Providers,
    IReadOnlyList<ModelEntry> Models,
    string? CurrentModel);

/// <summary>一次改动对生效配置的影响。</summary>
public sealed record ChangeEffectView(
    bool RequiresRestart,
    bool InvalidatesHistory,
    bool AffectsNewDialogueSessions)
{
    /// <summary>没有影响的改动。</summary>
    public static ChangeEffectView None { get; } = new(false, false, false);
}

/// <summary>一次模型选择的结果。</summary>
public sealed record ModelSelectionView(bool Changed, ChangeEffectView Effect);

/// <summary>一次模型注销的结果。</summary>
public sealed record ModelRemovalView(ChangeEffectView Effect, IReadOnlyList<Error> Failures);

/// <summary>一次目录导入的结果。</summary>
public sealed record CatalogImportView(
    string Source,
    IReadOnlyList<string> Notes,
    IReadOnlyList<string> PlaceholderProviders);

/// <summary>一次流程导入的结果。</summary>
public sealed record FlowImportView(string Target, int Flows, int Nodes, IReadOnlyList<string> Notes);

/// <summary>一个设置项。</summary>
public sealed record SettingEntryView(
    string Path,
    string Name,
    string Value,
    bool FromUserLayer,
    string ValueHint = "",
    bool Editable = true);

/// <summary>一个配置节。</summary>
public sealed record SettingSectionView(string Name, IReadOnlyList<SettingEntryView> Entries);

/// <summary>工具树的一项。</summary>
public sealed record ToolCatalogEntry(
    string Path,
    string Name,
    string Description,
    string Parameters,
    string? Configuration);

/// <summary>启动摘要。</summary>
public sealed record StartupSummary(string? Model, int Providers, int Models, int Flows, int Tools);
