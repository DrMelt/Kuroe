namespace Kuroe.FlowDescription.Definition.Contract.Nodes;

/// <summary>输出校验规则表：节点声明的全部规则，规则名在表内唯一。只承载声明，不判定端口存在与规则成立。
/// 规则挂在执行配置上，容器与引用条目结构上无法携带。</summary>
/// <param name="Rules">规则项，按声明序。</param>
public sealed record OutputValidation(IReadOnlyList<OutputRule> Rules)
{
    /// <summary>一个节点可以声明的规则数量上限。</summary>
    public const int MaxRules = 16;

    /// <summary>一条规则里表达式的嵌套深度上限，端口与子表达式层数合并计算。</summary>
    public const int MaxExpressionDepth = 8;

    /// <summary>单个 All、Any 或 Count 的子表达式数量上限。</summary>
    public const int MaxOperands = 16;
}