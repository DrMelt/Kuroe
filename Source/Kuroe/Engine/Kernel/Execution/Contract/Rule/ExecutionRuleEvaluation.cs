using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Kernel.Execution.Contract.Rule;

/// <summary>一条规则在当前输出状态下的判定结果：规则声明、结果与引用端口的当前状态。
/// 端口尚未产出时结果为等待，缺失端口由端口状态派生。</summary>
/// <param name="Name">规则名。</param>
/// <param name="Outcome">判定结果。</param>
/// <param name="Message">规则提示文本，未给出时为空。</param>
/// <param name="Expression">规则表达式，原样携带供状态与诊断展示。</param>
/// <param name="Ports">规则引用的端口及当前状态，按表达式出现顺序去重。</param>
public sealed record ExecutionRuleEvaluation(
    ExecutionRuleName Name,
    ExecutionRuleOutcome Outcome,
    string? Message,
    ExecutionExpression Expression,
    IReadOnlyList<ExecutionRulePortEvaluation> Ports)
{
    /// <summary>尚未产出的引用端口，按表达式出现顺序。</summary>
    public IReadOnlyList<ExecutionPortName> MissingPorts =>
        [.. Ports
            .Where(port => port.State == ExecutionRulePortState.Missing)
            .Select(port => port.Name)];
}