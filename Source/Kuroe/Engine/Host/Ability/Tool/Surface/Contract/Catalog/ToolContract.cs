namespace Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;

/// <summary>工具的装载期契约：工具路径与路径变量名。流程编译按它校验节点映射。
/// 子树契约表示路径下有动态工具集合，白名单写其子树内任一路径都算放行。</summary>
/// <param name="Path">工具在工具层级里的完整路径。</param>
/// <param name="Variables">工具声明的路径变量名。</param>
public sealed record ToolContract(string Path, IReadOnlyList<string> Variables)
{
    /// <summary>路径是否代表一棵子树：白名单写子树内的路径也视为放行本契约。</summary>
    public bool Subtree { get; init; }

    /// <summary>可省略映射的路径变量名，省略时由工具使用默认值。</summary>
    public IReadOnlyList<string> OptionalVariables { get; init; } = [];
}