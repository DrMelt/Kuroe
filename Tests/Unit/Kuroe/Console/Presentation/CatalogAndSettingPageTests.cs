using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>目录页与设置页的呈现：目录页给出当前模型、提供商与模型两张清单，凭据只给状态，
/// 命令覆盖提供商与模型的增删改、选择与取消选择、导出与导入；设置页给出用户层文件路径与逐项来源，
/// 下级页只给可写设置项，编辑页按用户层是否设置给出删除命令。全程以端口替身驱动。</summary>
public sealed class CatalogAndSettingPageTests
{
    private static readonly StartupSummary Summary = new("示例模型", 1, 1, 1, 1);

    [Fact(DisplayName = "目录页给出当前模型字段、提供商与模型两个条目块，凭据只给状态")]
    public void Catalog_page_lists_providers_and_models()
    {
        PageView view = Content(catalog: Catalog()).Read(CatalogPath());

        Assert.Contains(PageViews.Fields(view), field => field.Text == "当前模型：示例模型");
        Assert.Equal(
            [PageBlockKind.Entries, PageBlockKind.Entries, PageBlockKind.Entries],
            PageViews.Kinds(view));
        PageEntry providerEntry = Assert.Single(PageViews.Entries(view), entry => entry.Action?.Target?.Key == PageKeys.Provider("示例提供商"));
        Assert.Equal(PageKeys.Provider("示例提供商"), providerEntry.Action!.Target!.Key);
        Assert.Contains(PageViews.Entries(view), entry => entry.Text.Contains($"示例提供商 · https://example.test · {CatalogLines.CredentialSet}", StringComparison.Ordinal));
        Assert.Contains(
            PageViews.Entries(view),
            entry => entry.Text.Contains($"占位提供商 · https://placeholder.test · {CatalogLines.CredentialPlaceholder}", StringComparison.Ordinal));
        Assert.Contains(PageViews.Entries(view), entry => entry.Text.Contains("示例模型 · 示例提供商 · provider-model · 当前", StringComparison.Ordinal));
        Assert.DoesNotContain(PageViews.Texts(view), line => line.Text.Contains("secret-key", StringComparison.Ordinal));
        PageEntry[] models = [.. PageViews.Entries(view).Where(entry => entry.Action?.Command?.Kind == PageCommandKind.SelectModel)];
        Assert.Equal(["示例模型"], models.Select(entry => entry.Action!.Command!.Subject));
    }

    [Fact(DisplayName = "提供商详情的提供商字段进详情区，模型条目进主内容，命令限定到该提供商")]
    public void Provider_detail_limits_commands_to_the_provider()
    {
        PageView view = Content(catalog: Catalog()).Read(CatalogPath().Append(PageKeys.Provider("示例提供商")));

        Assert.Equal("示例提供商", view.Name);
        Assert.Equal(
            ["提供商：示例提供商", "端点：https://example.test", $"凭据：{CatalogLines.CredentialSet}"],
            PageViews.Fields(view).Select(field => field.Text));
        Assert.Contains(PageViews.Entries(view), entry => entry.Text.Contains("示例模型 · 示例提供商 · provider-model", StringComparison.Ordinal));
        Assert.Equal(
            [
                new PageCommand(PageCommandKind.SetProviderKey, "示例提供商"),
                new PageCommand(PageCommandKind.AddModel, "示例提供商"),
            ],
            view.Commands);
        Assert.Equal("示例模型", Assert.Single(PageViews.Entries(view), entry => entry.Action is not null).Action!.Command!.Subject);
    }

    [Fact(DisplayName = "目录页的菜单覆盖提供商与模型的维护、选择与导出导入")]
    public void Catalog_page_offers_every_maintenance_command()
    {
        PageView view = Content(catalog: Catalog()).Read(CatalogPath());

        Assert.Equal(
            [
                PageCommand.AddProvider,
                PageCommand.SetProviderKey,
                PageCommand.RemoveProvider,
                PageCommand.AddModel,
                PageCommand.SelectModel,
                PageCommand.RemoveModel,
                PageCommand.ExportCatalog,
                PageCommand.ImportCatalog,
            ],
            view.Commands);
    }

    [Fact(DisplayName = "目录为空与只有提供商时各给一行提示")]
    public void Empty_catalog_and_missing_models_say_so()
    {
        PageView empty = Content().Read(CatalogPath());
        Assert.Contains(PageViews.Entries(empty), entry => entry.Text == CatalogLines.NoProvider);
        Assert.Contains(PageViews.Entries(empty), entry => entry.Text == CatalogLines.NoModelRegistered);

        StubCatalogPort providers = new()
        {
            Snapshot = new CatalogView(
                [new ProviderEntry("示例提供商", "https://example.test", false)],
                [],
                "示例模型"),
        };
        PageView partial = Content(catalog: providers).Read(CatalogPath());
        Assert.DoesNotContain(PageViews.Entries(partial), entry => entry.Text == CatalogLines.NoProvider);
        Assert.Contains(PageViews.Entries(partial), entry => entry.Text == CatalogLines.NoModelRegistered);
    }

    [Fact(DisplayName = "目录只读页取同一份快照，菜单只有刷新与返回")]
    public void Catalog_list_page_is_read_only()
    {
        PageNavigator navigator = new(Content(catalog: Catalog()), PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Catalog));
        navigator.Enter(navigator.Children.First(child => child.Name == PageNames.CatalogList));

        Assert.Contains(PageViews.Texts(navigator.Main), line => line.Text == "当前模型：示例模型");
        Assert.Equal([PageNames.Refresh, PageNames.Back], navigator.Menu.Select(item => item.Label));
    }

    [Fact(DisplayName = "设置页给出用户层文件字段与每节一个条目块，逐项标记来源")]
    public void Setting_page_lists_sections_and_sources()
    {
        StubSettingsPort settings = Settings();

        PageView view = Content(settings: settings).Read(SettingsPath());

        Assert.Contains(PageViews.Fields(view), field => field.Text == $"{SettingLines.UserLayer}{settings.UserLayerFile}");
        Assert.Contains(PageViews.Texts(view), line => line is { Text: "运行时", Tone: Tone.Section });
        Assert.Contains(PageViews.Entries(view), entry => entry.Text.Contains(SettingLines.Set, StringComparison.Ordinal));
        Assert.Contains(PageViews.Entries(view), entry => entry.Text.Contains(SettingLines.Unset, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "设置页的下级页只给可写设置项")]
    public void Setting_page_offers_only_writable_entries()
    {
        StubSettingsPort settings = Settings();

        PageView view = Content(settings: settings).Read(SettingsPath());

        // 模型选择由目录维护，按路径不可写，因此不进入编辑列表
        Assert.Equal(
            [PageKeys.Setting("Logging:Level"), PageKeys.Setting("Assistant:Language")],
            view.Children.Select(child => child.Key));
        Assert.Contains("Assistant:Language", view.Children[1].Name, StringComparison.Ordinal);
        Assert.Equal(
            view.Children.Select(child => child.Key),
            PageViews.Entries(view).Where(entry => entry.Action is not null).Select(entry => entry.Action!.Target!.Key));
        Assert.Empty(view.Commands);
    }

    [Fact(DisplayName = "设置项编辑页把路径、项名、当前值与来源放进详情区，主内容不另给清单")]
    public void Setting_detail_states_the_entry()
    {
        PageView view = Content(settings: Settings())
            .Read(SettingsPath().Append(PageKeys.Setting("Assistant:Language")));

        IReadOnlyList<PageField> fields = PageViews.Fields(view.Detail);
        Assert.Contains(fields, field => field.Text == "设置项：Assistant:Language");
        Assert.Contains(fields, field => field.Text == "名称：回复语言");
        Assert.Contains(fields, field => field.Text == "当前值：zh-CN");
        Assert.Contains(fields, field => field.Text == $"来源：{SettingLines.Set}");
        Assert.Empty(view.Main);
    }

    [Fact(DisplayName = "写作新值一律给出，用户层已设置时另有删除用户层设置")]
    public void Setting_detail_offers_clear_only_when_set_in_the_user_layer()
    {
        StubSettingsPort settings = Settings();

        PageView set = Content(settings: settings).Read(SettingsPath().Append(PageKeys.Setting("Assistant:Language")));
        PageView unset = Content(settings: settings).Read(SettingsPath().Append(PageKeys.Setting("Logging:Level")));

        Assert.Equal([PageCommand.SetSetting, PageCommand.ClearSetting], set.Commands);
        Assert.Equal([PageCommand.SetSetting], unset.Commands);
    }

    [Fact(DisplayName = "经导航从主菜单进设置页与设置项编辑页，逐级标题按路径给出")]
    public void Navigation_walks_into_settings()
    {
        PageNavigator navigator = new(Content(settings: Settings()), PageCatalog.Root());
        navigator.Start();
        navigator.Enter(navigator.Current.Children.First(child => child.Name == PageNames.Settings));
        navigator.Enter(navigator.Children.First(child => child.Name.Contains("Assistant:Language", StringComparison.Ordinal)));

        Assert.Equal(
            [PageNames.Root, PageNames.Settings, PageKeys.Setting("Assistant:Language")],
            navigator.Path.Keys);
        Assert.Contains(PageViews.Fields(navigator.Detail), field => field.Text == "设置项：Assistant:Language");
        Assert.Empty(navigator.Main);
        Assert.Equal(
            [PageNames.Refresh, CommandLabels.SetSetting, CommandLabels.ClearSetting, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        navigator.Back();

        Assert.Equal([PageNames.Root, PageNames.Settings], navigator.Path.Keys);
        Assert.Equal(PageNames.Settings, navigator.Path.Leaf);
    }

    [Fact(DisplayName = "设置项标识无法定位时给未接入提示")]
    public void Unknown_setting_entries_say_so()
    {
        PageView view = Content(settings: Settings())
            .Read(SettingsPath().Append(PageKeys.Setting("没有:这一项")));

        Assert.Equal(PageNames.Missing, Assert.Single(PageViews.Texts(view)).Text);
    }

    /// <summary>目录页的层级路径。</summary>
    private static PagePath CatalogPath() => PagePath.Empty.Append(PageNames.Root).Append(PageNames.Catalog);

    /// <summary>设置页的层级路径。</summary>
    private static PagePath SettingsPath() => PagePath.Empty.Append(PageNames.Root).Append(PageNames.Settings);

    /// <summary>一个含两个提供商与一个模型的目录。</summary>
    private static StubCatalogPort Catalog() => new()
    {
        Snapshot = new CatalogView(
            [
                new ProviderEntry("示例提供商", "https://example.test", false),
                new ProviderEntry("占位提供商", "https://placeholder.test", true),
            ],
            [new ModelEntry("示例模型", "示例提供商", "provider-model", true)],
            "示例模型"),
    };

    /// <summary>两份设置节，其中一项已在用户层设置，另一项不可按路径写入。</summary>
    private static StubSettingsPort Settings()
    {
        StubSettingsPort settings = new();
        settings.SettingSections.Add(new SettingSectionView(
            "运行时",
            [
                new SettingEntryView("Runtime:Model", "模型", "示例模型", false),
                new SettingEntryView("Logging:Level", "日志级别", "Information", false),
            ]));
        settings.SettingSections.Add(new SettingSectionView(
            "助手",
            [new SettingEntryView("Assistant:Language", "回复语言", "zh-CN", true)]));
        settings.ReadOnlyPaths.Add("Runtime:Model");
        settings.UserLayerPaths.Add("Assistant:Language");

        return settings;
    }

    /// <summary>装配一个内容来源，目录与设置端口由用例给出，其余端口给空替身。</summary>
    private static TuiPageContent Content(
        StubCatalogPort? catalog = null,
        StubSettingsPort? settings = null) =>
        new(
            new StubTaskReader(),
            Summary,
            FakeTime.At(),
            new StubAssistantSessions(),
            new StubFlowTemplates(),
            new StubFlowLibrary(),
            new StubToolCatalog(),
            catalog ?? new StubCatalogPort(),
            settings ?? new StubSettingsPort());
}