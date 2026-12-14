using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.Execution.Contract;

/// <summary>一次执行在本轮的契约状态：步骤、执行状态、尚缺的契约输出端口、无法完成上报与规则判定结果。</summary>
public sealed record ExecutionStatus(
    ExecutionStepId Step,
    ExecutionState State,
    IReadOnlyList<ExecutionPortName> OutstandingOutputs,
    CannotCompleteReport? CannotComplete)
{
    /// <summary>本轮各条输出规则的判定结果，已上报无法完成时为空。</summary>
    public IReadOnlyList<ExecutionRuleEvaluation> RuleEvaluations { get; init; } = [];

    /// <summary>按执行请求、完整输出状态与执行状态算出本轮状态。</summary>
    public static ExecutionStatus Of(
        ExecutionRequest request,
        ExecutionOutputState outputs,
        ExecutionState state)
    {
        ExecutionContract contract = ExecutionContractRules.Of(outputs);
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> produced =
            contract.Outputs ?? new Dictionary<ExecutionPortName, ExecutionOutputValue>();
        IReadOnlyList<ExecutionPortName> outstanding =
        [
            .. request.OutputPorts
                .Where(port => port.Origin == ExecutionOutputOrigin.Contract && port.Required)
                .Where(port => !produced.ContainsKey(port.Name))
                .Select(port => port.Name),
        ];

        return new ExecutionStatus(
            request.Step,
            state,
            outstanding,
            contract.CannotComplete)
        {
            RuleEvaluations = contract.CannotComplete is null
                ? ExecutionRuleEvaluator.Inspect(request, outputs.Outputs)
                : [],
        };
    }
}
