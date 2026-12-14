using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>MAF 端口计划到展示端口的映射：种类取自计划，常量标记取自开始端口模式。开始端口的输入来源按提交要求与宿主绑定决定。</summary>
internal static class MafPortView
{
    internal static string Kind(ExecutionPortKind kind) => kind switch
    {
        ExecutionPortKind.Context => "Context",
        ExecutionPortKind.Signal => "Signal",
        _ => "Text",
    };

    internal static string TypeName(string? typeName, ExecutionPortKind kind) =>
        string.IsNullOrWhiteSpace(typeName) ? Kind(kind) : typeName;

    internal static FlowPortView Start(MafStartPort port, string? text) =>
        new(port.Name.Value, TypeName(port.TypeName, port.Kind), text ?? port.Value)
        {
            Constant = port.Mode == MafPortMode.Constant,
        };

    internal static FlowStartPortView Template(MafStartPort port, bool hostBound)
    {
        FlowStartKind kind = FlowStartKind.Content;
        if (port.Value is not null)
        {
            kind = FlowStartKind.Fixed;
        }
        else if (!port.RequiresInput)
        {
            kind = FlowStartKind.Automatic;
        }
        else if (hostBound)
        {
            kind = FlowStartKind.Host;
        }

        return new(
            port.Name.Value,
            TypeName(port.TypeName, port.Kind),
            port.Description,
            port.Default,
            port.Value,
            kind,
            hostBound && port.Value is null ? "当前模型" : null)
        {
            Constant = port.Mode == MafPortMode.Constant,
        };
    }

    internal static FlowPortView Input(MafInputPort port) =>
        new(
            port.Name.Value,
            TypeName(port.TypeName, port.Kind),
            port.Source ?? port.DefaultText ?? port.Description,
            port.Trigger)
        {
            Static = port.Static,
        };

    internal static FlowPortView Output(MafOutputPort port) =>
        new(
            port.Name.Value,
            TypeName(port.TypeName, port.Kind),
            port.Description ?? port.Value,
            port.Trigger)
        {
            Constant = port.Constant,
        };
}