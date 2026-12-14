using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Definition.Contract.Validation;

/// <summary>输出校验规则：规则只属于执行配置，引用条目、容器与不派发执行的节点都不能携带；
/// 规则名非空白且表内唯一，组合子项非空，表达式引用的端口必须落在本节点的可交回输出端口集合内，
/// 规则数量、表达式深度与单项子表达式数量都受上限约束。只读声明，不判断端口产出方与必填性。</summary>
public static partial class NodeSpecRules
{
    /// <summary>检查节点的输出校验规则表，逐条经 <paramref name="fail"/> 报出。</summary>
    public static void CheckOutputValidation(this NodeSpec node, ValidationMessageHandler fail)
    {
        if (node.Spec?.OutputValidation is not { } validation)
        {
            return;
        }

        if (node.Use is not null)
        {
            fail("引用节点不能声明输出校验规则，规则属于被引用的定义。");

            return;
        }

        if (node.IsContainer)
        {
            fail("容器不是执行节点，不能声明输出校验规则。");

            return;
        }

        if (node.Type?.Shape is { DispatchesExecutions: false })
        {
            fail($"{node.Kind?.Value ?? "执行"} 节点不派发执行，不能声明输出校验规则。");

            return;
        }

        if (validation.Rules.Count > OutputValidation.MaxRules)
        {
            fail($"输出校验规则最多声明 {OutputValidation.MaxRules} 条。");
        }

        HashSet<string> names = [];
        IReadOnlySet<PortName> submittable = PortRules.SubmittablePorts(node.Outputs, Emission(node))
            .Select(port => port.Name)
            .ToHashSet();

        foreach (OutputRule rule in validation.Rules)
        {
            CheckRuleName(rule.Name, names, fail);
            CheckExpressionStructure(rule.Expression, rule.Name, submittable, depth: 1, fail);
        }
    }

    /// <summary>节点的产出模式：未写执行配置时按逐次发布。</summary>
    private static NodeEmission Emission(NodeSpec node) => node.Spec?.Emission ?? NodeEmission.Repeated;

    /// <summary>规则名非空白且表内唯一。</summary>
    private static void CheckRuleName(string name, HashSet<string> names, ValidationMessageHandler fail)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            fail("输出校验规则名不能为空。");

            return;
        }

        if (!names.Add(name))
        {
            fail($"输出校验规则名 {name} 重复。");
        }
    }

    /// <summary>逐层检查表达式：深度、单项子表达式数量、组合子项与端口引用。</summary>
    private static void CheckExpressionStructure(
        OutputExpression expression,
        string rule,
        IReadOnlySet<PortName> submittable,
        int depth,
        ValidationMessageHandler fail)
    {
        if (depth > OutputValidation.MaxExpressionDepth)
        {
            fail($"输出校验规则 {rule} 的表达式嵌套超过 {OutputValidation.MaxExpressionDepth} 层。");

            return;
        }

        switch (expression)
        {
            case OutputExpression.All all:
                CheckOperands(all.Operands, "All", rule, submittable, depth, fail);
                break;

            case OutputExpression.Any any:
                CheckOperands(any.Operands, "Any", rule, submittable, depth, fail);
                break;

            case OutputExpression.Negation not:
                CheckExpressionStructure(not.Operand, rule, submittable, depth + 1, fail);
                break;

            case OutputExpression.Port port:
                CheckPort(port.Name, rule, submittable, fail);
                break;

            case OutputExpression.Count count:
                CheckCount(count, rule, submittable, depth, fail);
                break;

            default:
                throw new InvalidOperationException($"不认识的输出校验表达式 {expression.GetType().Name}。");
        }
    }

    /// <summary>组合子项：非空且不超过单项子表达式数量上限，逐项继续检查。</summary>
    private static void CheckOperands(
        IReadOnlyList<OutputExpression> operands,
        string kind,
        string rule,
        IReadOnlySet<PortName> submittable,
        int depth,
        ValidationMessageHandler fail)
    {
        if (operands.Count == 0)
        {
            fail($"输出校验规则 {rule} 的 {kind} 至少要写一个表达式。");

            return;
        }

        if (operands.Count > OutputValidation.MaxOperands)
        {
            fail($"输出校验规则 {rule} 的 {kind} 子表达式最多 {OutputValidation.MaxOperands} 个。");

            return;
        }

        foreach (OutputExpression operand in operands)
        {
            CheckExpressionStructure(operand, rule, submittable, depth + 1, fail);
        }
    }

    /// <summary>个数统计：子项按组合检查，给定值落在 0 到子项数之间。</summary>
    private static void CheckCount(
        OutputExpression.Count count,
        string rule,
        IReadOnlySet<PortName> submittable,
        int depth,
        ValidationMessageHandler fail)
    {
        CheckOperands(count.Operands, "Count", rule, submittable, depth, fail);

        if (count.Operands.Count > 0 && (count.Value < 0 || count.Value > count.Operands.Count))
        {
            fail($"输出校验规则 {rule} 的 Count 给定值必须在 0 到 {count.Operands.Count} 之间。");
        }
    }

    /// <summary>端口引用必须落在本节点的可交回输出端口集合内。</summary>
    private static void CheckPort(
        PortName name,
        string rule,
        IReadOnlySet<PortName> submittable,
        ValidationMessageHandler fail)
    {
        if (!submittable.Contains(name))
        {
            fail($"输出校验规则 {rule} 的端口 {name.Value} 不是可交回的输出端口。");
        }
    }
}