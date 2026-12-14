using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;
using Kuroe.Host.Platform.CatalogModel;
using Kuroe.Host.Platform.Configuration;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Host.Composition.Tool;

/// <summary>核心状态查询工具源：任务、目录、流程与设置四组查询工具。函数按本轮放行创建。</summary>
internal sealed class KuroeInfoToolSource(
    ITaskReader tasks,
    ICatalogView catalog,
    IFlowTemplateCatalog flows,
    ISettingsView settings,
    TimeProvider time) : ToolSource(Entries(tasks, catalog, flows, settings, time))
{
    /// <summary>按只读视图建立全部查询工具的条目。</summary>
    private static IReadOnlyList<ToolEntry> Entries(
        ITaskReader tasks,
        ICatalogView catalog,
        IFlowTemplateCatalog flows,
        ISettingsView settings,
        TimeProvider time) =>
    [
        new(TaskListKuroeInfoTool.Definition, _ => new TaskListKuroeInfoTool(tasks).Function),
        new(TaskDetailKuroeInfoTool.Definition, _ => new TaskDetailKuroeInfoTool(tasks, time).Function),
        new(ExecutionDetailKuroeInfoTool.Definition, _ => new ExecutionDetailKuroeInfoTool(tasks, time).Function),
        new(CatalogKuroeInfoTool.Definition, _ => new CatalogKuroeInfoTool(catalog).Function),
        new(FlowListKuroeInfoTool.Definition, _ => new FlowListKuroeInfoTool(flows).Function),
        new(FlowDetailKuroeInfoTool.Definition, _ => new FlowDetailKuroeInfoTool(flows).Function),
        new(SettingsKuroeInfoTool.Definition, _ => new SettingsKuroeInfoTool(settings).Function),
    ];
}