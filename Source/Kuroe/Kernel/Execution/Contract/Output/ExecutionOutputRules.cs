using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Kernel.Execution.Contract.Output;

/// <summary>执行输出的完整性：执行请求声明的每个输出端口都必须产出，不分契约段与执行器段，也不分必填与否。</summary>
public static class ExecutionOutputRules
{
    /// <summary>按执行请求的输出端口声明序把两段已产出端口装配为最终产出，未产出的端口不补值。</summary>
    public static ExecutionOutput Assemble(ExecutionRequest request, ExecutionOutputCache outputs)
    {
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> produced = outputs.Produced;
        List<ExecutionOutputValue> values = [];
        foreach (ExecutionOutputPort port in request.OutputPorts)
        {
            if (produced.TryGetValue(port.Name, out ExecutionOutputValue? value))
            {
                values.Add(value);
            }
        }

        return ExecutionOutput.FromPorts(values);
    }
    /// <summary>执行请求声明而尚未产出的输出端口，按声明序。</summary>
    public static IReadOnlyList<ExecutionOutputPort> Missing(
        ExecutionRequest request,
        ExecutionOutputCache outputs) =>
        Missing(request, outputs.Produced.Keys);

    /// <summary>已产出的端口名里还缺的执行输出端口，按声明序。</summary>
    public static IReadOnlyList<ExecutionOutputPort> Missing(
        ExecutionRequest request,
        IEnumerable<ExecutionPortName> produced)
    {
        HashSet<ExecutionPortName> seen = [.. produced];

        return [.. request.OutputPorts.Where(port => !seen.Contains(port.Name))];
    }

    /// <summary>全部输出端口已产出时通过，否则给出输出不完整错误。</summary>
    public static ErrorOr<Success> EnsureComplete(
        ExecutionRequest request,
        ExecutionOutputCache outputs) =>
        EnsureComplete(request, outputs.Produced.Keys);

    /// <summary>已产出的端口名覆盖全部输出端口时通过，否则给出输出不完整错误。</summary>
    public static ErrorOr<Success> EnsureComplete(
        ExecutionRequest request,
        IEnumerable<ExecutionPortName> produced) =>
        Missing(request, produced) is { Count: > 0 } missing
            ? [Incomplete(missing)]
            : Result.Success;

    /// <summary>输出不完整：执行请求声明而尚未产出的端口。</summary>
    public static Error Incomplete(IReadOnlyList<ExecutionOutputPort> missing) =>
        Error.Validation(
            ExecutionErrorCodes.OutputIncomplete,
            $"执行输出不完整，端口 {string.Join('、', missing.Select(port => port.Name))} 尚未产出。");
}