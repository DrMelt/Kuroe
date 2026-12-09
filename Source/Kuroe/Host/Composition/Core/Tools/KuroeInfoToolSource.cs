using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;
using Kuroe.Host.Platform.Catalogs;
using Kuroe.Host.Platform.Configuration;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Host.Composition.Tools;

/// <summary>核心状态查询工具源：任务、目录、流程与设置四组查询工具。任一定义放行时创建全部载体。</summary>
internal sealed class KuroeInfoToolSource(
    ITaskReader tasks,
    ICatalogView catalog,
    IFlowTemplateCatalog flows,
    ISettingsView settings,
    TimeProvider time) : IToolSource
{
    /// <inheritdoc/>
    public IReadOnlyList<ToolDefinition> Definitions { get; } =
    [
        .. new TaskKuroeInfoTool(tasks, time).Functions.Select(function => function.Definition),
        .. new CatalogKuroeInfoTool(catalog).Functions.Select(function => function.Definition),
        .. new FlowKuroeInfoTool(flows).Functions.Select(function => function.Definition),
        .. new SettingsKuroeInfoTool(settings).Functions.Select(function => function.Definition),
    ];

    /// <inheritdoc/>
    public IReadOnlyList<ITool> Create(ToolContext context)
    {
        List<ITool> tools = [];
        Add(new TaskKuroeInfoTool(tasks, time));
        Add(new CatalogKuroeInfoTool(catalog));
        Add(new FlowKuroeInfoTool(flows));
        Add(new SettingsKuroeInfoTool(settings));

        return tools;

        void Add(ITool tool)
        {
            if (context.AllowsAny(tool))
            {
                tools.Add(tool);
            }
        }
    }
}