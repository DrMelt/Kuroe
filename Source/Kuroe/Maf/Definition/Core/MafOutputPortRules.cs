using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Maf.Definition;

/// <summary>MAF 输出端口计划的查找：区分由执行产出的端口与装配期固定常量端口。
/// 由执行产出的端口即执行请求声明的输出端口集合，与定义层可交回端口口径一致：
/// 动态端口与运行期常量端口都在其中，只有装配期已定值的固定常量端口除外。</summary>
public static class MafOutputPortRules
{
    /// <summary>端口是否为固定常量端口：值在装配期确定，不由执行产出。</summary>
    public static bool IsFixedConstant(this MafOutputPort port) => port.Constant && port.Value is not null;

    /// <summary>由执行产出的端口，按声明序：排除固定常量端口。</summary>
    public static IReadOnlyList<MafOutputPort> ExecutablePorts(this IReadOnlyList<MafOutputPort> ports) =>
        [.. ports.Where(port => !port.IsFixedConstant())];

    /// <summary>规则表引用的输出端口名，按表达式出现顺序去重。没有规则时为空。</summary>
    public static IReadOnlyList<PortName> ReferencedPorts(ExecutionRuleTable? rules)
    {
        if (rules is not { Rules.Count: > 0 } table)
        {
            return [];
        }

        List<PortName> names = [];
        foreach (ExecutionRule rule in table.Rules)
        {
            Collect(rule.Expression, names);
        }

        return names;

        static void Collect(ExecutionExpression expression, List<PortName> names)
        {
            switch (expression)
            {
                case ExecutionExpression.All all:
                    CollectOperands(all.Operands, names);
                    break;

                case ExecutionExpression.Any any:
                    CollectOperands(any.Operands, names);
                    break;

                case ExecutionExpression.Not not:
                    Collect(not.Operand, names);
                    break;

                case ExecutionExpression.Port port when !names.Contains(new PortName(port.Name.Value)):
                    names.Add(new PortName(port.Name.Value));
                    break;

                case ExecutionExpression.Count count:
                    CollectOperands(count.Operands, names);
                    break;
            }
        }

        static void CollectOperands(IReadOnlyList<ExecutionExpression> operands, List<PortName> names)
        {
            foreach (ExecutionExpression operand in operands)
            {
                Collect(operand, names);
            }
        }
    }

    /// <summary>规则引用而不由执行产出的端口，按出现顺序去重。为空表示规则只引用执行请求声明过的端口。</summary>
    public static IReadOnlyList<PortName> UnproducedPorts(
        this IReadOnlyList<MafOutputPort> ports,
        ExecutionRuleTable? rules)
    {
        HashSet<PortName> produced = [.. ports.ExecutablePorts().Select(port => port.Name)];

        return [.. ReferencedPorts(rules).Where(name => !produced.Contains(name))];
    }
}