using Kuroe.Console.Ports;

namespace Kuroe.Console.Presentation;

/// <summary>目录页的文案与字段：当前模型字段、提供商与模型两条清单的条目、只读目录页的行与选择项。
/// 凭据只给是否已设置与是否为占位符，原文不进入行。渲染由界面决定。</summary>
internal static class CatalogLines
{
    /// <summary>当前未选择模型时的展示名。</summary>
    public const string NoModel = "未选择";

    /// <summary>目录里没有提供商时的一行提示。</summary>
    public const string NoProvider = "目录为空，选择「添加提供商」添加提供商。";

    /// <summary>目录里有提供商但没有模型时的一行提示。</summary>
    public const string NoModelRegistered = "还没有注册模型，选择「注册模型」把模型注册到提供商。";

    /// <summary>凭据已设置。</summary>
    public const string CredentialSet = "凭据已设置";

    /// <summary>凭据仍是导出时的占位符。</summary>
    public const string CredentialPlaceholder = "凭据是占位符";

    /// <summary>只读目录页的正文行：当前模型、提供商与模型两张清单。</summary>
    /// <param name="catalog">目录快照。</param>
    public static IReadOnlyList<ContentLine> Of(CatalogView catalog)
    {
        List<ContentLine> lines = [CurrentModelLine(catalog), ProviderSection(catalog.Providers.Count)];
        AddProviders(lines, catalog.Providers);
        lines.Add(ModelSection(catalog.Models.Count));
        AddModels(lines, catalog.Models);

        return lines;
    }

    /// <summary>当前模型的字段。</summary>
    /// <param name="catalog">目录快照。</param>
    public static PageField CurrentModelField(CatalogView catalog) =>
        new("当前模型", catalog.CurrentModel ?? NoModel, Tone.Normal);

    /// <summary>当前模型的一行。</summary>
    /// <param name="catalog">目录快照。</param>
    public static ContentLine CurrentModelLine(CatalogView catalog) =>
        new($"当前模型：{catalog.CurrentModel ?? NoModel}", Tone.Normal);

    /// <summary>提供商清单的区块标题。</summary>
    /// <param name="count">提供商数量。</param>
    public static string ProviderTitle(int count) => $"提供商 {count} 个";

    /// <summary>模型清单的区块标题。</summary>
    /// <param name="count">模型数量。</param>
    public static string ModelTitle(int count) => $"模型 {count} 个";

    /// <summary>提供商清单的区块标题行，只读目录页使用。</summary>
    /// <param name="count">提供商数量。</param>
    public static ContentLine ProviderSection(int count) => new(ProviderTitle(count), Tone.Section);

    /// <summary>模型清单的区块标题行，只读目录页使用。</summary>
    /// <param name="count">模型数量。</param>
    public static ContentLine ModelSection(int count) => new(ModelTitle(count), Tone.Section);

    /// <summary>一个提供商的一条：名称、端点与凭据状态。</summary>
    /// <param name="provider">提供商。</param>
    public static PageEntry ProviderEntry(ProviderEntry provider)
    {
        ContentLine line = ProviderLine(provider);

        return PageEntry.Plain(line.Text, line.Tone);
    }

    /// <summary>一个模型的一条，当前模型另行标注。</summary>
    /// <param name="model">模型。</param>
    public static PageEntry ModelEntry(ModelEntry model)
    {
        ContentLine line = ModelLine(model);

        return PageEntry.Plain(line.Text, line.Tone);
    }

    /// <summary>提供商详情的字段：名称、端点与凭据状态。</summary>
    /// <param name="provider">提供商。</param>
    public static IReadOnlyList<PageField> ProviderFields(ProviderEntry provider) =>
    [
        new("提供商", provider.Name, Tone.Normal),
        new("端点", provider.Endpoint, Tone.Hint),
        new(
            "凭据",
            provider.CredentialSet ? CredentialSet : CredentialPlaceholder,
            provider.CredentialSet ? Tone.Normal : Tone.Warning),
    ];

    /// <summary>一个提供商的一行。</summary>
    /// <param name="provider">提供商。</param>
    public static ContentLine ProviderLine(ProviderEntry provider) =>
        new(
            $"{provider.Name} · {provider.Endpoint} · "
            + (provider.CredentialSet ? CredentialSet : CredentialPlaceholder),
            provider.CredentialSet ? Tone.Normal : Tone.Warning);

    /// <summary>一个模型的一行，当前模型另行标注。</summary>
    /// <param name="model">模型。</param>
    public static ContentLine ModelLine(ModelEntry model) =>
        new(
            $"{model.Name} · {model.Provider} · {model.ProviderModel}"
            + (model.Selected ? " · 当前" : string.Empty),
            model.Selected ? Tone.Success : Tone.Normal);

    /// <summary>选择提供商或模型时的一项。</summary>
    /// <param name="provider">提供商。</param>
    public static string PickProvider(ProviderEntry provider) =>
        $"{provider.Name} · {provider.Endpoint} · {(provider.CredentialSet ? CredentialSet : CredentialPlaceholder)}";

    /// <summary>选择模型时的一项。</summary>
    /// <param name="model">模型。</param>
    public static string PickModel(ModelEntry model) =>
        $"{model.Name} · {model.Provider} · {model.ProviderModel}{(model.Selected ? " · 当前" : string.Empty)}";

    /// <summary>提供商清单：一行一个提供商。</summary>
    private static void AddProviders(List<ContentLine> lines, IReadOnlyList<ProviderEntry> providers)
    {
        if (providers.Count == 0)
        {
            lines.Add(new ContentLine(NoProvider, Tone.Hint));

            return;
        }

        lines.AddRange(providers.Select(ProviderLine));
    }

    /// <summary>模型清单：一行一个模型，当前模型另行标注。</summary>
    private static void AddModels(List<ContentLine> lines, IReadOnlyList<ModelEntry> models)
    {
        if (models.Count == 0)
        {
            lines.Add(new ContentLine(NoModelRegistered, Tone.Hint));

            return;
        }

        lines.AddRange(models.Select(ModelLine));
    }
}

/// <summary>目录维护动作的结果文案：每个动作成功只写一行，文案只在这里出现。</summary>
internal static class CatalogResults
{
    /// <summary>添加提供商成功。</summary>
    /// <param name="provider">提供商名称。</param>
    public static string ProviderAdded(string provider) => $"已添加提供商 {provider}。";

    /// <summary>更换凭据成功。</summary>
    /// <param name="provider">提供商名称。</param>
    public static string KeyChanged(string provider) => $"已更换 {provider} 的凭据。";

    /// <summary>删除提供商成功。</summary>
    /// <param name="provider">提供商名称。</param>
    public static string ProviderRemoved(string provider) => $"已删除提供商 {provider}。";

    /// <summary>注册模型成功。</summary>
    /// <param name="model">本地模型名。</param>
    public static string ModelAdded(string model) => $"已注册模型 {model}。";

    /// <summary>注销模型成功。</summary>
    /// <param name="model">模型名。</param>
    public static string ModelRemoved(string model) => $"已注销模型 {model}。";

    /// <summary>注销的是当前模型，选择一并取消。</summary>
    /// <param name="model">模型名。</param>
    public static string CurrentModelRemoved(string model) => $"已注销当前模型 {model}，选择一并取消。";

    /// <summary>注销当前模型成功但取消选择未生效。</summary>
    /// <param name="model">模型名。</param>
    public static string CurrentModelKept(string model) => $"已注销当前模型 {model}，取消选择未生效。";

    /// <summary>取消选择模型成功。</summary>
    public const string ModelUnselected = "已取消选择模型。";

    /// <summary>本来就未选择模型。</summary>
    /// <param name="model">当前模型的展示名。</param>
    public static string ModelAlreadyNone(string model) => $"当前模型 {model}。";

    /// <summary>选择模型成功。</summary>
    /// <param name="model">模型名。</param>
    public static string ModelSelected(string model) => $"已选择模型 {model}。";

    /// <summary>导出目录成功，凭据已替换。</summary>
    /// <param name="path">写入的绝对路径。</param>
    public static string Exported(string path) => $"已导出到 {path}，凭据已替换为占位符。";

    /// <summary>导入目录成功。</summary>
    /// <param name="source">来源文件的绝对路径。</param>
    public static string Imported(string source) => $"已从 {source} 合并导入。";

    /// <summary>导入后仍是占位符的提供商需要更换凭据的指引。</summary>
    /// <param name="providers">仍是占位符的提供商。</param>
    public static string ReplacePlaceholders(IReadOnlyList<string> providers) =>
        $"用「{CommandLabels.SetProviderKey}」替换占位符凭据：{string.Join('、', providers)}";

    /// <summary>模型选择只影响新建会话时的一句说明。</summary>
    public const string NewSessionsOnly = "模型只影响新建会话，已有会话保持原配置。";

    /// <summary>注册模型的指引：没有已注册模型或模型未注册时给出。</summary>
    public static string RegisterModel() =>
        $"在「{PageNames.Catalog}」菜单的「{CommandLabels.AddModel}」里注册模型。";
}