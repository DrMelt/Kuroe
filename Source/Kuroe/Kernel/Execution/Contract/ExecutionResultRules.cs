using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Kernel.Execution.Contract;

/// <summary>执行结果规则：执行器产出的展开与校验、契约交回的合并，以及最终装配时的输出齐备。
/// 声明的输出端口未全部产出时给出输出不完整错误，有无法完成上报时不做齐备校验。</summary>
public static class ExecutionResultRules
{
    /// <summary>把一次执行的运行器产出与契约交回装配为最终结果，并保证声明的输出端口齐备。</summary>
    public static ErrorOr<ExecutionOutput> Assemble(
        ExecutionRequest request,
        ExecutionContract contract,
        ExecutionOutput output)
    {
        ErrorOr<IReadOnlyList<ExecutionOutputValue>> expanded = ExpandExecutor(request, output);
        if (expanded.IsError)
        {
            return expanded.ErrorsOrEmptyList;
        }

        List<ExecutionOutputValue> values = [.. expanded.Value];
        HashSet<ExecutionPortName> seen = [.. values.Select(value => value.Port)];
        ErrorOr<Success> submitted = MergeContract(request, contract, seen, values);
        if (submitted.IsError)
        {
            return submitted.ErrorsOrEmptyList;
        }

        ErrorOr<Success> valid = ValidateValues(request, values);
        if (valid.IsError)
        {
            return valid.ErrorsOrEmptyList;
        }

        return contract.CannotComplete is null
            && ExecutionOutputRules.Missing(request, seen) is { Count: > 0 } missing
                ? [ExecutionOutputRules.Incomplete(missing)]
                : ExecutionOutput.FromPorts(values);
    }

    /// <summary>展开并校验执行器产出：内容产出覆盖全部承载内容的执行器端口，端口交回须为执行器端口且值形状合法。</summary>
    public static ErrorOr<IReadOnlyList<ExecutionOutputValue>> ExpandExecutor(
        ExecutionRequest request,
        ExecutionOutput output)
    {
        Dictionary<ExecutionPortName, ExecutionOutputPort> declared =
            request.OutputPorts.ToDictionary(port => port.Name);
        List<ExecutionOutputValue> values = [];
        HashSet<ExecutionPortName> seen = [];

        if (output.Kind == ExecutionOutputKind.Content)
        {
            // 内容只覆盖承载内容的执行器端口；无法由内容覆盖的端口（如 Context）留待齐备校验报缺失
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

        ErrorOr<Success> valid = ValidateValues(request, values);

        return valid.IsError ? valid.ErrorsOrEmptyList : values;
    }

    /// <summary>校验端口值的形状与触发位：端口须已声明，值形态按端口种类判定，不承载触发的端口必须驱动下游。</summary>
    public static ErrorOr<Success> ValidateValues(
        ExecutionRequest request,
        IReadOnlyList<ExecutionOutputValue> values)
    {
        Dictionary<ExecutionPortName, ExecutionOutputPort> declared =
            request.OutputPorts.ToDictionary(port => port.Name);

        foreach (ExecutionOutputValue value in values)
        {
            if (!declared.TryGetValue(value.Port, out ExecutionOutputPort? port))
            {
                return Undeclared(value.Port);
            }

            ErrorOr<Success> valid = ValidateValue(port, value);
            if (valid.IsError)
            {
                return valid.ErrorsOrEmptyList;
            }
        }

        return Result.Success;
    }

    /// <summary>把契约交回的端口值合并进装配值：须为契约端口、不重复，重复时由契约值覆盖执行器值。</summary>
    private static ErrorOr<Success> MergeContract(
        ExecutionRequest request,
        ExecutionContract contract,
        HashSet<ExecutionPortName> seen,
        List<ExecutionOutputValue> values)
    {
        if (contract.Outputs is not { } submitted)
        {
            return Result.Success;
        }

        Dictionary<ExecutionPortName, ExecutionOutputPort> declared =
            request.OutputPorts.ToDictionary(port => port.Name);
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

        return Result.Success;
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