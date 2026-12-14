using ApiHub.Shared.Models;
using Kuroe.Console.PortContract;
using Kuroe.Host.Ability.Runner.Llm.Tool;
using Kuroe.Host.Composition.CatalogModel;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console;

/// <summary>启动摘要的合成：由宿主目录、当前模型、流程模板与工具集合合成，展示层不接触这些服务。</summary>
/// <param name="catalog">提供商与模型目录。</param>
/// <param name="models">当前模型的选择。</param>
/// <param name="flows">流程模板目录。</param>
/// <param name="tools">工具集合。</param>
internal sealed class TuiStartupSummary(
    CatalogService catalog,
    ModelService models,
    IFlowTemplateCatalog flows,
    ToolCollection tools)
{
    /// <summary>未选择模型时的展示名。</summary>
    public const string NoModel = "未选择";

    /// <summary>此刻的启动摘要。</summary>
    public StartupSummary Read()
    {
        CatalogContents contents = catalog.Snapshot();
        IReadOnlyList<FlowTemplateView> templates = flows.All();
        int flowCount = templates.Select(flow => flow.Name).Distinct(StringComparer.Ordinal).Count();

        return new StartupSummary(
            models.Current?.Value ?? NoModel,
            contents.Providers.Length,
            contents.Models.Length,
            flowCount,
            tools.Names.Count);
    }
}