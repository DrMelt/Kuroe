using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

/// <summary>路径参数规则集合：声明哪些参数按路径解析，并在绑定期校验规则与参数声明一致。</summary>
/// <param name="Rules">路径规则，按声明顺序。</param>
public sealed record ToolPathPolicy(IReadOnlyList<ToolPathRule> Rules)
{
    /// <summary>没有路径规则。</summary>
    public static ToolPathPolicy Empty { get; } = new([]);

    /// <summary>是否存在路径规则。</summary>
    public bool HasRules => Rules.Count > 0;

    /// <summary>把规则绑定到参数声明。规则重复、引用未声明参数或引用非文本参数时交回内部错误。</summary>
    public ErrorOr<ToolPathBinding> Bind(IReadOnlyList<ToolParameter> parameters)
    {
        if (!HasRules)
        {
            return ToolPathBinding.Empty;
        }

        if (Rules.GroupBy(rule => rule.Parameter).FirstOrDefault(group => group.Count() > 1) is { } duplicate)
        {
            return ToolErrors.Internal($"路径参数 {duplicate.Key.Value} 重复。");
        }

        List<ToolPathParameter> bound = [];
        foreach (ToolPathRule rule in Rules)
        {
            ToolParameter? parameter = parameters.FirstOrDefault(candidate => candidate.Name == rule.Parameter);
            if (parameter is null)
            {
                return ToolErrors.Internal($"路径参数 {rule.Parameter.Value} 未声明。");
            }

            if (parameter.Shape is not IToolTextParameter text)
            {
                return ToolErrors.Internal($"路径参数 {rule.Parameter.Value} 只能是文本或文本列表。");
            }

            bound.Add(new ToolPathParameter(parameter, text, rule.Access));
        }

        return new ToolPathBinding(bound);
    }
}