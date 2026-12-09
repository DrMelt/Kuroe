namespace Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

/// <summary>路径参数规则：参数名与路径准入。路径不是参数值形态，而是对文本参数的解析策略。</summary>
/// <param name="Parameter">按路径解析的参数名。</param>
/// <param name="Access">路径准入，为空表示只执行路径范围边界。</param>
public sealed record ToolPathRule(ToolName Parameter, ToolPathAccess? Access);