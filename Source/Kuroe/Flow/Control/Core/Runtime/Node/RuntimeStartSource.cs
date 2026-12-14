using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Control.Runtime.Node;

/// <summary>流程开始端口在任务内的来源状态：任务启动即已放行，版本恒为 1，按动态需要值的端口给出任务启动时确定的内容。</summary>
internal sealed class RuntimeStartSource : ISourceState
{
    private readonly Publication _publication;
    private readonly Dictionary<PortName, IReadOnlyList<ContextValue>> _constants = [];

    public RuntimeStartSource(IReadOnlyList<Port> ports, IPortTexts startPorts)
    {
        Dictionary<PortName, IReadOnlyList<ContextValue>> content = [];
        foreach (Port port in ports)
        {
            if (port.IsConstant || !PortRules.RequiresValue(port.Type))
            {
                continue;
            }

            if (startPorts.Text(port.Name) is { Length: > 0 } text)
            {
                content[port.Name] = [new ContextValue(new StartSource(port.Name), text)];
            }
        }

        foreach (PortName name in ports
            .Where(port => port.IsConstant && PortRules.RequiresValue(port.Type))
            .Select(port => port.Name))
        {
            if (startPorts.Text(name) is { Length: > 0 } text)
            {
                _constants[name] = [new ContextValue(new StartSource(name), text)];
            }
        }

        _publication = new Publication(1, new Dictionary<PortName, bool>(), content);
    }

    /// <inheritdoc/>
    public bool Released => true;

    /// <inheritdoc/>
    public long Revision => 1;

    /// <inheritdoc/>
    public bool Triggers(PortName port) => true;

    /// <summary>开始端口的内容产出。</summary>
    public IReadOnlyList<ContextValue> OutputValues(PortName port) => _publication.Output(port);

    /// <summary>常量开始端口的静态取值，只供常量读取，不进入普通输出。</summary>
    public IReadOnlyList<ContextValue> ConstantValues(PortName port) =>
        _constants.GetValueOrDefault(port) ?? [];
}