using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

namespace Kuroe.Host.Ability.Tool.Contract;

/// <summary>工具源里的一条：函数定义与按工具绑定创建函数的工厂。</summary>
/// <param name="Definition">函数的定义。</param>
/// <param name="Create">按工具绑定创建函数。</param>
public sealed record ToolEntry(ToolDefinition Definition, Func<ToolBinding, ToolFunction> Create)
{
    /// <summary>用不依赖执行绑定的函数工厂建立条目。</summary>
    public static ToolEntry Of(ToolDefinition definition, Func<ToolFunction> create) =>
        new(definition, _ => create());
}