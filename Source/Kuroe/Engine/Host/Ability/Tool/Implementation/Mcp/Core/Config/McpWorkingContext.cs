namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;

/// <summary>一次执行解析 MCP 工作目录的上下文：工作区根、默认工作目录与工具端口解析出的变量值。</summary>
/// <param name="WorkspaceRoot">工作区根目录。</param>
/// <param name="DefaultWorkingDirectory">没有端口映射时的工作目录，通常是任务工作目录。</param>
/// <param name="VariableValues">工具路径前缀到路径变量取值的对应表；显式映射的变量值为 null 表示端口没有取值。</param>
public sealed record McpWorkingContext(
    string WorkspaceRoot,
    string DefaultWorkingDirectory,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string?>> VariableValues)
{
    /// <summary>只给出工作区根的上下文，默认工作目录为工作区根，没有端口映射。</summary>
    /// <param name="workspaceRoot">工作区根目录。</param>
    public static McpWorkingContext At(string workspaceRoot) =>
        new(workspaceRoot, workspaceRoot, new Dictionary<string, IReadOnlyDictionary<string, string?>>());
}
