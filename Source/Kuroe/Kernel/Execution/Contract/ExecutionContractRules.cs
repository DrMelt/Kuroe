using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Kernel.Execution.Contract;

/// <summary>执行契约的端口整理与校验：端口归属与合并、触发位规则、未声明端口、必填齐备与无法完成上报。</summary>
public static class ExecutionContractRules
{
    /// <summary>以无法完成收口时的失败原因，保留错误码与说明。</summary>
    public static ExecutionFailure CannotCompleteFailure(CannotCompleteReport report) =>
        ExecutionFailures.CannotComplete(report);

    /// <summary>由输出状态派生本轮契约：契约段为空时不给端口，上报位原样带出。</summary>
    public static ExecutionContract Of(ExecutionOutputState state) =>
        new(
            state.Outputs.ContractOutputs.Count > 0 ? state.Outputs.ContractOutputs : null,
            state.CannotComplete);

    /// <summary>把本次交回的契约端口合并进已有产出，同名端口由本次值覆盖。只接受 <see cref="ExecutionOutputOrigin.Contract"/> 端口。</summary>
    public static ErrorOr<IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue>> MergeOutputs(
        ExecutionRequest request,
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue>? existing,
        IReadOnlyList<ExecutionOutputValue> values)
    {
        if (values.Count == 0)
        {
            return [Error.Validation(ExecutionErrorCodes.Contract, "端口产出为空。")];
        }

        IReadOnlyList<ExecutionOutputPort> contractPorts =
            [.. request.OutputPorts.Where(port => port.Origin == ExecutionOutputOrigin.Contract)];
        if (contractPorts.Count == 0)
        {
            return [Error.Validation(ExecutionErrorCodes.Contract, "该执行没有需要交回的契约端口。")];
        }

        Dictionary<ExecutionPortName, ExecutionOutputValue> submitted = [];
        foreach (ExecutionOutputValue value in values)
        {
            ErrorOr<ExecutionPortName> name = ExecutionPortName.Create(value.Port.Value);
            if (name.IsError)
            {
                return name.ErrorsOrEmptyList;
            }

            if (contractPorts.Find(name.Value) is not { } port)
            {
                return [Error.Validation(
                    ExecutionErrorCodes.Contract,
                    $"不认识契约端口 {name.Value}，可提交 {string.Join('、', contractPorts.Select(entry => entry.Name))}。")];
            }

            if (!submitted.TryAdd(name.Value, value with { Port = name.Value }))
            {
                return [Error.Validation(ExecutionErrorCodes.Contract, $"端口 {name.Value} 重复提交。")];
            }

            if (!port.CarriesTrigger && !value.Fires)
            {
                return [Error.Validation(
                    ExecutionErrorCodes.Contract,
                    $"端口 {name.Value} 不承载触发，必须驱动下游，不能给出不触发值。")];
            }
        }

        Dictionary<ExecutionPortName, ExecutionOutputValue> merged = [];
        if (existing is not null)
        {
            foreach ((ExecutionPortName name, ExecutionOutputValue value) in existing)
            {
                if (contractPorts.Find(name) is null)
                {
                    return [Error.Validation(
                        ExecutionErrorCodes.Contract,
                        $"已有契约端口 {name} 不再声明。")];
                }

                merged[name] = value with { Port = name };
            }
        }

        foreach ((ExecutionPortName name, ExecutionOutputValue value) in submitted)
        {
            merged[name] = value;
        }

        return merged;
    }

    /// <summary>按执行请求校验契约的端口归属与键一致性。端口齐备由执行输出完整性判定。</summary>
    public static ErrorOr<Success> Validate(ExecutionRequest request, ExecutionContract contract)
    {
        if (contract.Outputs is not { } outputs)
        {
            return Result.Success;
        }

        Dictionary<ExecutionPortName, ExecutionOutputPort> contractPorts = request.OutputPorts
            .Where(port => port.Origin == ExecutionOutputOrigin.Contract)
            .ToDictionary(port => port.Name);

        foreach ((ExecutionPortName port, ExecutionOutputValue value) in outputs)
        {
            if (!contractPorts.ContainsKey(port))
            {
                return [Error.Validation(ExecutionErrorCodes.Contract, $"契约包含未声明端口 {port}。")];
            }

            if (value.Port != port)
            {
                return [Error.Validation(ExecutionErrorCodes.Contract, $"执行产出端口 {value.Port} 与契约键 {port} 不一致。")];
            }
        }

        return Result.Success;
    }
}
