using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Console.Navigation;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>首屏横幅：按启动摘要给出当前模型、目录规模与流程规模，缺提供商、模型或工具时给指引，
/// 只在主菜单首次读取时给出，回到主菜单不再显示。</summary>
public sealed class BannerLinesTests
{
    [Fact(DisplayName = "横幅给出当前模型、目录规模与流程规模")]
    public void Banner_states_the_model_and_the_catalog_size()
    {
        IReadOnlyList<PageLine> lines = BannerLines.Of(new StartupSummary("示例模型", 2, 5, 3, 4));

        Assert.Contains(lines, line => line.Text.Contains("示例模型", StringComparison.Ordinal));
        Assert.Contains(
            lines,
            line => line.Text.Contains("2 个提供商", StringComparison.Ordinal)
                && line.Text.Contains("5 个模型", StringComparison.Ordinal)
                && line.Text.Contains("流程模板 3 条", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "缺提供商与工具时各给一条指引，有提供商时再给模型指引")]
    public void Missing_pieces_each_get_a_guide()
    {
        IReadOnlyList<PageLine> lines = BannerLines.Of(new StartupSummary("未选择", 0, 0, 0, 0));

        Assert.Contains(lines, line => line.Text == StartupGuidance.AddProvider);
        Assert.Contains(lines, line => line.Text == StartupGuidance.AddTool);
        Assert.DoesNotContain(lines, line => line.Text == StartupGuidance.AddModel);

        Assert.Contains(
            BannerLines.Of(new StartupSummary("示例模型", 1, 0, 1, 1)),
            line => line.Text == StartupGuidance.AddModel);
    }

    [Fact(DisplayName = "装配齐全时不给指引，末行是按键说明")]
    public void Complete_setup_has_no_guide()
    {
        IReadOnlyList<PageLine> lines = BannerLines.Of(new StartupSummary("示例模型", 1, 1, 1, 1));

        Assert.DoesNotContain(lines, line => line.Text == StartupGuidance.AddProvider);
        Assert.DoesNotContain(lines, line => line.Text == StartupGuidance.AddModel);
        Assert.DoesNotContain(lines, line => line.Text == StartupGuidance.AddTool);
        Assert.Equal(StartupGuidance.Keys, lines[^1].Text);
    }

    [Fact(DisplayName = "首屏横幅只在主菜单首次读取时给出，回到主菜单不再显示")]
    public void Banner_appears_only_on_the_first_root_read()
    {
        TuiPageContent content = new(
            new StubTaskReader(),
            new StartupSummary("示例模型", 1, 1, 1, 1),
            FakeTime.At(),
            new StubAssistantSessions(),
            new StubFlowTemplates(),
            new StubFlowLibrary(),
            new StubToolCatalog(),
            new StubCatalogPort(),
            new StubSettingsPort(),
            TestPresentations.Catalog(),
            new ProcessRecordPresentationCatalog(),
            TestPageShapes.Registry());

        PageDocument first = content.Read(PagePath.Empty.Append(PageNames.Root));
        PageDocument second = content.Read(PagePath.Empty.Append(PageNames.Root));

        Assert.Contains(PageViews.Texts(first), line => line.Text.Contains("示例模型", StringComparison.Ordinal));
        Assert.DoesNotContain(PageViews.Texts(second), line => line.Text.Contains("示例模型", StringComparison.Ordinal));
        Assert.Equal(
            PageCatalog.Root().Children.Count,
            PageViews.Entries(second).Count(entry => entry.Action is not null));
    }
}