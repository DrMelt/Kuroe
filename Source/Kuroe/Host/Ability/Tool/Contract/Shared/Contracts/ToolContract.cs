namespace Kuroe.Host.Ability.Tool.Contract.Shared.Contracts;

/// <summary>工具的装载期契约：工具路径、路径变量名与工作路径模板。流程编译按它校验节点映射。</summary>
/// <param name="Path">工具在工具层级里的完整路径。</param>
/// <param name="Variables">工具声明的路径变量名。</param>
/// <param name="WorkingPath">程序工作目录的模板，可含路径变量。</param>
public sealed record ToolContract(string Path, IReadOnlyList<string> Variables, string? WorkingPath = null);