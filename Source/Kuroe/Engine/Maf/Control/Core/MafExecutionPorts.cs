using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>MAF 端口计划到执行契约端口的映射，保留端口说明。</summary>
internal static class MafExecutionPorts
{
    /// <summary>输出端口映射。</summary>
    internal static ExecutionOutputPort Output(MafOutputPort port) =>
        new(
            new ExecutionPortName(port.Name.Value),
            port.Kind,
            port.Required,
            port.Trigger,
            port.Description)
        {
            Origin = port.Origin,
        };

    /// <summary>输入端口映射。</summary>
    internal static ExecutionInputPort Input(MafInputPort port) =>
        new(
            new ExecutionPortName(port.Name.Value),
            port.Kind,
            port.Required,
            port.DefaultText,
            port.Description);
}