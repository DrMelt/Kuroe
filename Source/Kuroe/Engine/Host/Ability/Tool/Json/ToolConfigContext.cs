namespace Kuroe.Host.Ability.Tool.Json;

/// <summary>解释配置时的上下文。</summary>
/// <param name="WorkDirectory">工作目录，相对路径以此为基准。</param>
public sealed record ToolConfigContext(string WorkDirectory);
