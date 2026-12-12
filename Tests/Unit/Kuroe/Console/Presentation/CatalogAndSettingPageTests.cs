using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>目录页与设置页的呈现：目录页给出当前模型、提供商与模型两张表，凭据只给状态，
/// 命令覆盖提供商与模型的选择、注销、导出与导入；设置页给出用户层文件路径与可编辑设置表，
/// 下级页只给可写设置项，编辑页把当前值作为输入初值并按用户层是否设置给出删除命令。全程以端口替身驱动。</summary>
public sealed class CatalogAndSettingPageTests
{
    private static readonly StartupSummary Summary = new("示例模型", 1, 1, 1, 1);

    [Fact(DisplayName = "目录页给出当前模型字段、提供商与模型两张表，凭据只给状态")]
    public void Catalog_page_lists_providers_and_models()
    {
        PageDocument view = Content(catalog: Catalog()).Read(CatalogPath());

        Assert.Contains(PageViews.Fields(view), field => field.Text == "当前模型：示例模型");
        Assert.Equal(
            [typeof(PageSegment.Fields), typeof(PageSegment.Table), typeof(PageSegment.Table)],
            PageViews.Segments(view).Select(segment => segment.GetType()));
        IReadOnlyList<PageTable> tables = PageViews.Tables(view);
        Assert.Equal(["名称", "端点", "凭据"], tables[0].Columns);
        PageTableRow providerRow = Assert.Single(tables[0].Rows, row => row.Action?.Target?.Key == PageKeys.Provider("示例提供商"));
        Assert.Equal(PageKeys.Provider("示例提供商"), providerRow.Action!.Target!.Key);
        Assert.Equal(["示例提供商", "https://example.test", CatalogLines.CredentialSet], providerRow.Cells);
        Assert.Contains(
            tables[0].Rows,
            row => row.Cells[0] == "占位提供商" && row.Cells[2] == CatalogLines.CredentialPlaceholder);
        Assert.Equal(["模型", "提供商", "提供商模型", "当前"], tables[1].Columns);
        PageTableRow modelRow = Assert.Single(tables[1].Rows, row => row.Action?.Command?.Kind == PageCommandKind.SelectModel);
        Assert.Equal(["示例模型", "示例提供商", "provider-model", "当前"], modelRow.Cells);
        Assert.Equal("示例模型", modelRow.Action!.Command!.Subject);
        Assert.DoesNotContain(
            tables.SelectMany(table => table.Rows).SelectMany(row => row.Cells),
            cell => cell.Contains("secret-key", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "提供商详情的提供商字段在正文前部，模型表随后，命令限定到该提供商")]
    public void Provider_detail_limits_commands_to_the_provider()
    {
        PageDocument view = Content(catalog: Catalog()).Read(CatalogPath().Append(PageKeys.Provider("示例提供商")));

        Assert.Equal("示例提供商", view.Name);
        Assert.Equal(
            ["名称：示例提供商", "端点：https://example.test", $"凭据：{CatalogLines.CredentialSet}"],
            PageViews.Fields(view).Select(field => field.Text));
        PageTableRow modelRow = Assert.Single(PageViews.TableRows(view), row => row.Action is not null);
        Assert.Equal(["示例模型", "示例提供商", "provider-model", "当前"], modelRow.Cells);
        Assert.Equal(
            [
                new PageCommand(PageCommandKind.SetProviderKey, "示例提供商"),
                new PageCommand(PageCommandKind.AddModel, "示例提供商"),
                new PageCommand(PageCommandKind.RemoveModel, "示例提供商"),
                new PageCommand(PageCommandKind.RemoveProvider, "示例提供商"),
            ],
            view.Commands);
    }

    [Fact(DisplayName = "目录页的菜单覆盖选择与注销模型、导出与导入目录")]
    public void Catalog_page_offers_every_maintenance_command()
    {
        PageDocument view = Content(catalog: Catalog()).Read(CatalogPath());

        Assert.Equal(
            [
                PageCommand.AddProvider,
                PageCommand.SelectModel,
                PageCommand.RemoveModel,
                PageCommand.ExportCatalog,
                PageCommand.ImportCatalog,
            ],
            view.Commands);
    }

    [Fact(DisplayName = "目录为空与只有提供商时表内各给一行提示")]
    public void Empty_catalog_and_missing_models_say_so()
    {
        PageDocument empty = Content().Read(CatalogPath());
        IReadOnlyList<PageTable> tables = PageViews.Tables(empty);
        Assert.Contains(tables[0].Rows, row => row.Cells[0] == CatalogLines.NoProvider);
        Assert.Contains(tables[1].Rows, row => row.Cells[0] == CatalogLines.NoModelRegistered);

        StubCatalogPort providers = new()
        {
            Snapshot = new CatalogView(
                [new ProviderEntry("示例提供商", "https://example.test", false)],
                [],
                "示例模型"),
        };
        PageDocument partial = Content(catalog: providers).Read(CatalogPath());
        IReadOnlyList<PageTable> partialTables = PageViews.Tables(partial);
        Assert.DoesNotContain(partialTables[0].Rows, row => row.Cells[0] == CatalogLines.NoProvider);
        Assert.Contains(partialTables[1].Rows, row => row.Cells[0] == CatalogLines.NoModelRegistered);
    }

    [Fact(DisplayName = "添加提供商页给出名称、端点与掩码凭据表单")]
    public void Add_provider_page_shows_the_form()
    {
        PageDocument view = Content(catalog: Catalog()).Read(CatalogPath().Append(PageKeys.AddProvider));

        Assert.Equal(PageNames.AddProvider, view.Name);
        PageForm form = Assert.IsType<PageViewModel.FormPage>(view.View).Value;
        Assert.Equal(CatalogLines.AddProviderFormTitle, form.Title);
        Assert.Equal(PageCommand.SubmitProvider, form.Submit);
        Assert.Equal(
            [CommandLabels.ProviderNameTitle, CommandLabels.ProviderEndpointTitle, CommandLabels.ProviderKeyTitle],
            form.Items.Select(item => item.Label));
        Assert.True(Assert.IsType<FormField>(form.Items[2]).Secret);
        Assert.Equal(CatalogLines.AddProviderHint, form.Hint);
        Assert.Equal([PageCommand.SubmitProvider], view.Commands);
    }

    [Fact(DisplayName = "目录表的长名称、端点与模型名完整进入单元格")]
    public void Catalog_tables_keep_long_values()
    {
        string provider = new('商', 40);
        string endpoint = new('e', 80);
        string model = new('模', 40);
        string providerModel = new('p', 80);
        StubCatalogPort catalog = new()
        {
            Snapshot = new CatalogView(
                [new ProviderEntry(provider, endpoint, false)],
                [new ModelEntry(model, provider, providerModel, true)],
                model),
        };

        PageDocument view = Content(catalog: catalog).Read(CatalogPath());
        IReadOnlyList<PageTable> tables = PageViews.Tables(view);

        Assert.Contains(tables[0].Rows, row => row.Cells[0] == provider && row.Cells[1] == endpoint);
        Assert.Contains(
            tables[1].Rows,
            row => row.Cells[0] == model && row.Cells[1] == provider && row.Cells[2] == providerModel);
        Assert.DoesNotContain(
            tables.SelectMany(table => table.Rows).SelectMany(row => row.Cells),
            cell => cell.Contains(Truncation.Mark, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "设置页给出用户层文件字段与一张可编辑设置表，逐项标记来源")]
    public void Setting_page_lists_writable_entries_and_sources()
    {
        StubSettingsPort settings = Settings();

        PageDocument view = Content(settings: settings).Read(SettingsPath());

        Assert.Contains(PageViews.Fields(view), field => field.Text == $"{SettingLines.UserLayer}：{settings.UserLayerFile}");
        PageTable table = Assert.Single(PageViews.Tables(view));
        Assert.Equal(["节", "项", "当前值", "来源"], table.Columns);
        Assert.Equal(2, table.Rows.Count);
        Assert.Contains(table.Rows, row => row.Cells.SequenceEqual(["运行时", "日志级别", "Information", SettingLines.Unset]));
        Assert.Contains(table.Rows, row => row.Cells.SequenceEqual(["助手", "回复语言", "zh-CN", SettingLines.Set]));
        Assert.DoesNotContain(table.Rows, row => row.Cells[1] == "模型");
    }

    [Fact(DisplayName = "设置页的下级页只给可写设置项")]
    public void Setting_page_offers_only_writable_entries()
    {
        StubSettingsPort settings = Settings();

        PageDocument view = Content(settings: settings).Read(SettingsPath());

        // 模型选择由目录维护，按路径不可写，因此不进入编辑列表
        Assert.Equal(
            [PageKeys.Setting("Logging:Level"), PageKeys.Setting("Assistant:Language")],
            view.Children.Select(child => child.Key));
        Assert.Contains("Assistant:Language", view.Children[1].Name, StringComparison.Ordinal);
        Assert.Equal(
            view.Children.Select(child => child.Key),
            PageViews.TableRows(view)
                .Where(row => row.Action is not null)
                .Select(row => row.Action!.Target!.Key));
        Assert.Empty(view.Commands);
    }

    [Fact(DisplayName = "设置项编辑页把路径、项名、当前值与来源作为只读项，把新值作为可编辑项")]
    public void Setting_detail_states_the_entry()
    {
        PageDocument view = Content(settings: Settings())
            .Read(SettingsPath().Append(PageKeys.Setting("Assistant:Language")));

        PageForm form = Assert.IsType<PageViewModel.FormPage>(view.View).Value;
        Assert.Equal(SettingLines.FormTitle, form.Title);
        Assert.Equal(PageCommand.SetSetting, form.Submit);
        Assert.Equal(SettingLines.EditHint, form.Hint);
        Assert.Equal(
            ["路径", "名称", "当前值", "值"],
            form.Items.Select(item => item.Label));
        Assert.Equal("Assistant:Language", Assert.IsType<FormValue>(form.Items[0]).Value);
        Assert.Equal("回复语言", Assert.IsType<FormValue>(form.Items[1]).Value);
        FormValue current = Assert.IsType<FormValue>(form.Items[2]);
        Assert.Equal("zh-CN", current.Value);
        Assert.Equal(SettingLines.Set, current.Source);
        Assert.Equal("zh-CN", Assert.IsType<FormField>(form.Items[3]).Initial);
        Assert.Contains(PageViews.Texts(view), line => line.Text == "取值：语言名称，如 中文、English");
    }

    [Fact(DisplayName = "用户层已设置时编辑页给出删除用户层设置，未设置时不给")]
    public void Setting_detail_offers_clear_only_when_set_in_the_user_layer()
    {
        StubSettingsPort settings = Settings();

        PageDocument set = Content(settings: settings).Read(SettingsPath().Append(PageKeys.Setting("Assistant:Language")));
        PageDocument unset = Content(settings: settings).Read(SettingsPath().Append(PageKeys.Setting("Logging:Level")));

        Assert.Equal([PageCommand.ClearSetting], set.Commands);
        Assert.Empty(unset.Commands);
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
        PageForm form = Assert.IsType<PageViewModel.FormPage>(navigator.View).Value;
        Assert.Equal("zh-CN", Assert.IsType<FormField>(form.Items[3]).Initial);
        Assert.Equal(
            [PageNames.Refresh, CommandLabels.ClearSetting, PageNames.Back],
            navigator.Menu.Select(item => item.Label));

        navigator.Back();

        Assert.Equal([PageNames.Root, PageNames.Settings], navigator.Path.Keys);
        Assert.Equal(PageNames.Settings, navigator.Path.Leaf);
    }

    [Fact(DisplayName = "设置项标识无法定位时给未接入提示")]
    public void Unknown_setting_entries_say_so()
    {
        PageDocument view = Content(settings: Settings())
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
                new SettingEntryView("Runtime:Model", "模型", "示例模型", false, "模型名"),
                new SettingEntryView(
                    "Logging:Level",
                    "日志级别",
                    "Information",
                    false,
                    "Trace、Debug、Information、Warning、Error、Critical、None"),
            ]));
        settings.SettingSections.Add(new SettingSectionView(
            "助手",
            [new SettingEntryView(
                "Assistant:Language",
                "回复语言",
                "zh-CN",
                true,
                "语言名称，如 中文、English")]));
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
            settings ?? new StubSettingsPort(),
            TestPresentations.Catalog(),
            new ProcessRecordPresentationCatalog(),
            TestPageShapes.Registry());
}