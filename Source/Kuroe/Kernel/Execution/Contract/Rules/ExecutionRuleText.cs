namespace Kuroe.Kernel.Execution.Contract.Rules;

/// <summary>规则引用端口的文本状态：已产出且触发、已产出且不触发、未产出。</summary>
public static class ExecutionRuleText
{
    /// <summary>端口状态按表达式顺序以中文逗号连接，未产出与不触发分开表述。</summary>
    /// <param name="ports">规则引用的端口及当前状态。</param>
    public static string PortStates(IReadOnlyList<ExecutionRulePortEvaluation> ports) =>
        string.Join('，', ports.Select(port => $"{port.Name}={State(port.State)}"));

    /// <summary>单个端口状态的文本。</summary>
    private static string State(ExecutionRulePortState state) => state switch
    {
        ExecutionRulePortState.Missing => "未产出",
        ExecutionRulePortState.Fired => "已产出且触发",
        ExecutionRulePortState.Unfired => "已产出且不触发",
        _ => throw new InvalidOperationException($"不认识的规则端口状态 {state}。"),
    };
}