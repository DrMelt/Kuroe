using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Errors;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;

namespace Kuroe.Kernel.Execution.Shared.Contract;

/// <summary>执行结果装配：合并执行器产出与契约交回，校验端口、产出方、形状与触发位。</summary>
public static class ExecutionResultRules
{
    /// <summary>把一次执行的运行器产出与契约交回装配为最终结果。空结果是合法结果。</summary>
    public static ErrorOr<ExecutionOutput> Assemble(
        ExecutionRequest request,
        ExecutionContract contract,
        ExecutionOutput output)
    {
        Dictionary<ExecutionPortName, ExecutionOutputPort> declared =
            request.OutputPorts.ToDictionary(port => port.Name);
        List<ExecutionOutputValue> values = [];
        HashSet<ExecutionPortName> seen = [];

        if (output.Kind == ExecutionOutputKind.Content)
        {
            foreach (ExecutionOutputPort port in request.OutputPorts
                .Where(port => port.Origin == ExecutionOutputOrigin.Executor))
            {
                if (port.Kind == ExecutionPortKind.Context)
                {
                    continue;
                }

                values.Add(new ExecutionOutputValue(
                    port.Name,
                    port.Kind == ExecutionPortKind.Text ? output.Content : null));
                seen.Add(port.Name);
            }
        }
        else
        {
            foreach (ExecutionOutputValue value in output.Values)
            {
                if (!declared.TryGetValue(value.Port, out ExecutionOutputPort? port))
                {
                    return Undeclared(value.Port);
                }

                if (port.Origin != ExecutionOutputOrigin.Executor)
                {
                    return [Error.Validation(
                        ExecutionErrorCodes.Contract,
                        $"端口 {value.Port} 由执行契约交回，执行器不能直接产出。")];
                }

                if (!seen.Add(value.Port))
                {
                    return Duplicate(value.Port);
                }

                values.Add(value);
            }
        }

        if (contract.Outputs is { } submitted)
        {
            foreach ((ExecutionPortName name, ExecutionOutputValue value) in submitted)
            {
                if (!declared.TryGetValue(name, out ExecutionOutputPort? port))
                {
                    return Undeclared(name);
                }

                if (port.Origin != ExecutionOutputOrigin.Contract)
                {
                    return [Error.Validation(
                        ExecutionErrorCodes.Contract,
                        $"端口 {name} 由执行器产出，不能通过契约交回。")];
                }

                if (!seen.Add(name))
                {
                    return Duplicate(name);
                }

                values.Add(value);
            }
        }

        foreach (ExecutionOutputValue value in values)
        {
            ExecutionOutputPort port = declared[value.Port];
            ErrorOr<Success> valid = ValidateValue(port, value);
            if (valid.IsError)
            {
                return valid.ErrorsOrEmptyList;
            }
        }

        if (string.IsNullOrWhiteSpace(contract.CannotCompleteReason))
        {
            ExecutionOutputPort? missing = request.OutputPorts.FirstOrDefault(port =>
                port.Origin == ExecutionOutputOrigin.Contract
                && port.Required
                && !seen.Contains(port.Name));
            if (missing is not null)
            {
                return [Error.Validation(
                    ExecutionErrorCodes.Contract,
                    $"执行缺少必填契约端口 {missing.Name}。")];
            }
        }

        return ExecutionOutput.FromPorts(values);
    }

    private static ErrorOr<Success> ValidateValue(ExecutionOutputPort port, ExecutionOutputValue value)
    {
        switch (port.Kind)
        {
            case ExecutionPortKind.Signal when !string.IsNullOrEmpty(value.Text):
                return [Error.Validation(
                    ExecutionErrorCodes.Contract,
                    $"Signal 端口 {port.Name} 不能带有文本。")];

            case ExecutionPortKind.Text when value.Text is null:
                return [Error.Validation(
                    ExecutionErrorCodes.Contract,
                    $"Text 端口 {port.Name} 必须给出文本。")];

            case ExecutionPortKind.Context when !string.IsNullOrEmpty(value.Text) && value.Parts.Count == 0:
                return [Error.Validation(
                    ExecutionErrorCodes.Contract,
                    $"Context 端口 {port.Name} 必须给出内容段与来源。")];

            case ExecutionPortKind.Context:
                if (value.Parts.Any(part =>
                    string.IsNullOrWhiteSpace(part.Source) && string.IsNullOrWhiteSpace(part.SourceKey)))
                {
                    return [Error.Validation(
                        ExecutionErrorCodes.Contract,
                        $"Context 端口 {port.Name} 的内容段缺少来源。")];
                }

                string joined = string.Join(
                    "\n\n",
                    value.Parts.Select(part => part.Text).Where(text => text.Length > 0));
                if (!string.Equals(joined, value.Text ?? string.Empty, StringComparison.Ordinal))
                {
                    return [Error.Validation(
                        ExecutionErrorCodes.Contract,
                        $"Context 端口 {port.Name} 的文本与内容段不一致。")];
                }

                break;
        }

        return !port.CarriesTrigger && !value.Fires
            ? [Error.Validation(
                ExecutionErrorCodes.Contract,
                $"端口 {port.Name} 不承载触发，必须驱动下游。")]
            : Result.Success;
    }

    private static Error Undeclared(ExecutionPortName port) =>
        Error.Validation(ExecutionErrorCodes.Contract, $"执行产出包含未声明端口 {port}。");

    private static Error Duplicate(ExecutionPortName port) =>
        Error.Validation(ExecutionErrorCodes.Contract, $"端口 {port} 重复产出。");
}
