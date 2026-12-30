using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;

/// <summary>从 MCP 服务定义建立装载期工具契约。stdio 服务以 mcp/&lt;服务名&gt; 为子树契约，路径变量 root 可省略并默认取任务工作目录；http 服务没有路径变量，不建立契约。</summary>
public static class McpToolContracts
{
    /// <summary>建立 stdio 服务的工具契约，http 服务不产生契约。</summary>
    /// <param name="servers">已校验的 MCP 服务定义。</param>
    public static IReadOnlyList<ToolContract> Create(IEnumerable<McpServerDefinition> servers) =>
        [
            .. servers
                .Where(server => server.Transport == McpTransportKind.Stdio)
                .Select(server => new ToolContract($"mcp/{server.Name}", server.WorkingDirectoryVariables)
                {
                    Subtree = true,
                    OptionalVariables = [PathVariables.RootName],
                }),
        ];
}
