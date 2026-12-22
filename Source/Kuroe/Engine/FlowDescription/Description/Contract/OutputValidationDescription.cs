namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>输出校验规则表：节点声明的全部规则，规则名在表内唯一。只承载声明，不判定端口存在与规则成立。</summary>
/// <param name="Rules">规则项，按声明序。</param>
public sealed record OutputValidationDescription(IReadOnlyList<OutputRuleDescription> Rules);