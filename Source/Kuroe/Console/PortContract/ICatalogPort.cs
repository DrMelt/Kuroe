using ErrorOr;

namespace Kuroe.Console.PortContract;

/// <summary>目录里的一个提供商：名称、端点与凭据状态。凭据只报是否已设置与是否为导出时的占位符，原文不进入这一层。</summary>
/// <param name="Name">提供商名称。</param>
/// <param name="Endpoint">端点地址。</param>
/// <param name="PlaceholderCredential">凭据仍为导出时的占位符，需要更换。</param>
internal sealed record ProviderEntry(string Name, string Endpoint, bool PlaceholderCredential)
{
    /// <summary>凭据已设置且不是占位符。</summary>
    public bool CredentialSet => !PlaceholderCredential;
}

/// <summary>目录里的一个模型：本地模型名、提供商、提供商模型名与是否为当前模型。</summary>
/// <param name="Name">本地模型名。</param>
/// <param name="Provider">所属提供商名称。</param>
/// <param name="ProviderModel">提供商侧的模型名。</param>
/// <param name="Selected">是否为当前模型。</param>
internal sealed record ModelEntry(string Name, string Provider, string ProviderModel, bool Selected);

/// <summary>目录的只读视图：提供商与模型清单与当前模型名，取自同一份快照。</summary>
internal sealed record CatalogView(
    IReadOnlyList<ProviderEntry> Providers,
    IReadOnlyList<ModelEntry> Models,
    string? CurrentModel);

/// <summary>一次改动对生效配置的影响，由库判定。重启后才生效、历史失效与新会话语言三项。</summary>
internal sealed record ChangeEffectView(
    bool RequiresRestart,
    bool InvalidatesHistory,
    bool AffectsNewDialogueSessions)
{
    /// <summary>没有影响的改动。</summary>
    public static ChangeEffectView None { get; } = new(false, false, false);
}

/// <summary>一次模型选择的结果：是否改动了用户层与改动的影响。</summary>
internal sealed record ModelSelectionView(bool Changed, ChangeEffectView Effect);

/// <summary>一次模型注销的结果：注销的是当前模型时选择一并取消，取消未生效时给出原因。</summary>
internal sealed record ModelRemovalView(ChangeEffectView Effect, IReadOnlyList<Error> Failures);

/// <summary>一次目录导入的结果：来源文件、逐条说明与导入后仍为占位符的提供商。</summary>
internal sealed record CatalogImportView(
    string Source,
    IReadOnlyList<string> Notes,
    IReadOnlyList<string> PlaceholderProviders);

/// <summary>模型与提供商目录的端口：查询与增删改、选择与取消选择、导出与导入都只转交宿主既有的目录与模型服务。
/// 返回错误集合即动作未生效，凭据校验、引用检查与合并规则都不在这一层。</summary>
internal interface ICatalogPort
{
    /// <summary>目录当前快照。</summary>
    CatalogView Read();

    /// <summary>新增提供商。</summary>
    /// <param name="name">提供商名称。</param>
    /// <param name="endpoint">端点地址。</param>
    /// <param name="credential">凭据原文。</param>
    ErrorOr<Success> AddProvider(string name, string endpoint, string credential);

    /// <summary>更换提供商凭据。</summary>
    /// <param name="provider">提供商名称。</param>
    /// <param name="credential">新凭据原文。</param>
    ErrorOr<Success> SetProviderKey(string provider, string credential);

    /// <summary>删除提供商，仍被模型引用时由目录拒绝。</summary>
    /// <param name="provider">提供商名称。</param>
    ErrorOr<Success> RemoveProvider(string provider);

    /// <summary>把模型注册到提供商，提供商模型名留空时取本地模型名。</summary>
    /// <param name="model">本地模型名。</param>
    /// <param name="provider">提供商名称。</param>
    /// <param name="providerModel">提供商侧的模型名，可留空。</param>
    ErrorOr<Success> AddModel(string model, string provider, string providerModel);

    /// <summary>选择已注册的模型。</summary>
    /// <param name="model">模型名。</param>
    ErrorOr<ModelSelectionView> SelectModel(string model);

    /// <summary>取消选择，本来就未选择时不改动用户层。</summary>
    ErrorOr<ModelSelectionView> UnselectModel();

    /// <summary>从目录注销模型，注销的是当前模型时选择一并取消。</summary>
    /// <param name="model">模型名。</param>
    ErrorOr<ModelRemovalView> RemoveModel(string model);

    /// <summary>导出脱敏目录，凭据替换为占位符，返回写入的绝对路径。</summary>
    /// <param name="target">目标文件路径。</param>
    ErrorOr<string> Export(string target);

    /// <summary>合并导入目录，已有条目不受影响。</summary>
    /// <param name="source">来源文件路径。</param>
    ErrorOr<CatalogImportView> Import(string source);
}