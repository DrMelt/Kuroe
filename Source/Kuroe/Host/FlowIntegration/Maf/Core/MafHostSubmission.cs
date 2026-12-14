using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Maf.Definition;

namespace Kuroe.Host.FlowIntegration.Maf;

/// <summary>MAF 流程的宿主开始输入：解析宿主开始输入表，准备任务目录与宿主取值，再交给 MAF 提交。</summary>
internal sealed class MafHostSubmission(
    IFlowSubmission submission,
    IMafFlowSource flows,
    IHostStartInputs hostInputs,
    IHostTaskStart host) : IFlowSubmission
{
    /// <inheritdoc/>
    public ErrorOr<FlowSubmission> Prepare(TaskId id, FlowName name, StartInputs inputs, string? title)
    {
        ErrorOr<MafFlowDefinition> found = flows.Find(name);
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved =
            hostInputs.Resolve(name, HostPorts(found.Value.StartPorts));
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        IReadOnlyDictionary<PortName, string> bindings = resolved.Value;
        List<Error> errors =
        [
            .. inputs.Values
                .Where(input => bindings.ContainsKey(input.Port))
                .Select(input => Error.Validation(FlowErrorCodes.TaskInput,
                    $"开始端口 {input.Port} 由宿主提供，不接受提交输入。")),
        ];
        if (errors.Count > 0)
        {
            return errors;
        }

        ErrorOr<IPortTexts> hostValues = host.Prepare(id, bindings);
        if (hostValues.IsError)
        {
            return hostValues.ErrorsOrEmptyList;
        }

        List<StartInput> values = [.. inputs.Values];
        foreach ((PortName port, string _) in bindings)
        {
            string? text = hostValues.Value.Text(port);
            if (text is null)
            {
                return [Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 的宿主输入没有给出值。")];
            }

            if (text.Length == 0)
            {
                return [Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 的宿主输入不能为空。")];
            }

            values.Add(new StartInput(port, text));
        }

        return submission.Prepare(id, name, new StartInputs(values), title);
    }

    /// <inheritdoc/>
    public ErrorOr<FlowRestore> Restore(TaskRecord record) => submission.Restore(record);

    private static IReadOnlyList<HostStartPort> HostPorts(IReadOnlyList<MafStartPort> ports) =>
        [.. ports.Select(port => new HostStartPort(
            port.Name,
            port.Value,
            port.Kind == ExecutionPortKind.Text && port.Value is null))];
}