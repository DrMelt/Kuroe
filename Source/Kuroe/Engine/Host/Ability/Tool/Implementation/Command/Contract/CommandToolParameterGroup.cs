using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

/// <summary>命令工具的互斥参数组：同一次调用至多给出组内一个参数。</summary>
/// <param name="Parameters">组内参数名，按声明顺序。</param>
public sealed record CommandToolParameterGroup(IReadOnlyList<ToolName> Parameters);
