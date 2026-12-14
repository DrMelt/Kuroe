using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Maf;

/// <summary>MAF 流程模板的宿主开始输入：把宿主开始输入表里的端口标记为由宿主给值。</summary>
internal sealed class MafHostTemplates(
    IFlowTemplateSource templates,
    IHostStartInputs hostInputs) : IFlowTemplateSource
{
    /// <inheritdoc/>
    public IReadOnlyList<FlowTemplateView> All() =>
        [.. templates.All().Select(Apply)];

    /// <inheritdoc/>
    public ErrorOr<FlowTemplateView> Find(FlowName name)
    {
        ErrorOr<FlowTemplateView> found = templates.Find(name);

        return found.IsError ? found.ErrorsOrEmptyList : Apply(found.Value);
    }

    private FlowTemplateView Apply(FlowTemplateView view)
    {
        IReadOnlyDictionary<PortName, string> bindings = hostInputs.Bindings(new FlowName(view.Name));
        if (bindings.Count == 0)
        {
            return view;
        }

        return view with
        {
            StartPorts = [.. view.StartPorts.Select(port => Apply(port, bindings))],
        };
    }

    private static FlowStartPortView Apply(
        FlowStartPortView port,
        IReadOnlyDictionary<PortName, string> bindings)
    {
        foreach ((PortName name, string input) in bindings)
        {
            if (name.Value == port.Name)
            {
                return port with { InputKind = FlowStartKind.Host, HostInput = input };
            }
        }

        return port;
    }
}