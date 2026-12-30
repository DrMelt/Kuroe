namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;

/// <summary>一次连接到 MCP 服务的会话：列出工具、调用工具并释放连接。</summary>
public interface IMcpToolSession : IAsyncDisposable
{
    /// <summary>列出服务端当前可用的工具。</summary>
    ValueTask<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(CancellationToken cancellationToken);

    /// <summary>调用服务端的指定工具。</summary>
    ValueTask<McpCallResult> CallToolAsync(
        string name,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken);
}
