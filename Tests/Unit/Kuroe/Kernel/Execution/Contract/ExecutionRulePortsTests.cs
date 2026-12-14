using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;
using Xunit;

namespace Kuroe.Kernel.Execution.Contract.Tests;

/// <summary>规则端口遍历按表达式出现顺序去重，重复引用不形成重复项。</summary>
public sealed class ExecutionRulePortsTests
{
    [Fact(DisplayName = "重复引用同一端口只保留一项")]
    public void ReferencedDeduplicatesPorts()
    {
        ExecutionPortName first = new("第一");
        ExecutionPortName second = new("第二");
        ExecutionExpression expression = new ExecutionExpression.All(
        [
            new ExecutionExpression.Port(first),
            new ExecutionExpression.Negation(new ExecutionExpression.Port(second)),
            new ExecutionExpression.Port(first, ExecutionTriggerState.Unfired),
        ]);

        IReadOnlyList<ExecutionPortName> names = ExecutionRulePorts.Referenced(expression);

        Assert.Equal([first, second], names);
    }
}