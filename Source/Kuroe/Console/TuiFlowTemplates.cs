using Kuroe.Console.PortContract;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console;

/// <summary>流程模板目录的只读实现：把宿主流程模板目录原样交成只读入口，界面只经端口取模板。</summary>
/// <param name="templates">宿主的流程模板目录。</param>
internal sealed class TuiFlowTemplates(IFlowTemplateCatalog templates) : IFlowTemplates
{
    /// <inheritdoc/>
    public IReadOnlyList<FlowTemplateView> All() => templates.All();
}