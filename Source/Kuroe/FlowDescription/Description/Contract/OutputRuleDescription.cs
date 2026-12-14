namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>一条输出校验规则：规则名用于诊断，表达式给出规则成立的条件，提示文本在规则不满足时使用。</summary>
/// <param name="Name">规则名，同一节点的规则表内唯一。</param>
/// <param name="Expression">规则成立的条件表达式。</param>
/// <param name="Message">规则不满足时的提示文本，未给出时由校验方措辞。</param>
public sealed record OutputRuleDescription(
    string Name,
    OutputExpressionDescription Expression,
    string? Message = null);