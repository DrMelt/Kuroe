using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;

/// <summary>按服务定义建立 MCP 连接的入口。每次调用建立独立连接，不在连接之间共享会话。</summary>
public interface IMcpServerConnector
{
    /// <summary>连接到给定 MCP 服务，失败时抛出异常或取消。</summary>
    Task<IMcpToolSession> ConnectAsync(McpServerDefinition server, CancellationToken cancellationToken);
}
