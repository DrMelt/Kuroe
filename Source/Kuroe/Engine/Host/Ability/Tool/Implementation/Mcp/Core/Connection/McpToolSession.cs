using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;

/// <summary>基于 MCP 客户端的工具会话：把 SDK 的工具描述与调用结果转换成宿主理解的形状。</summary>
internal sealed class McpToolSession : IMcpToolSession
{
    private readonly McpClient _client;
    private int _disposed;

    /// <summary>用已建立的 MCP 客户端建立会话。</summary>
    internal McpToolSession(McpClient client) => _client = client;

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(CancellationToken cancellationToken)
    {
        IList<McpClientTool> tools = await _client
            .ListToolsAsync(options: null, cancellationToken)
            .ConfigureAwait(false);

        return
        [
            .. tools.Select(tool => new McpToolDescriptor(
                tool.ProtocolTool.Name,
                tool.ProtocolTool.Description,
                tool.ProtocolTool.InputSchema.Clone(),
                tool.ProtocolTool.OutputSchema?.Clone())),
        ];
    }

    /// <inheritdoc/>
    public async ValueTask<McpCallResult> CallToolAsync(
        string name,
        IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        CallToolResult result = await _client
            .CallToolAsync(name, arguments, progress: null, options: null, cancellationToken)
            .ConfigureAwait(false);

        JsonTypeInfo<ContentBlock> contentType = (JsonTypeInfo<ContentBlock>)McpJsonUtilities
            .DefaultOptions
            .GetTypeInfo(typeof(ContentBlock));
        List<JsonElement> content =
        [
            .. result.Content.Select(block =>
                JsonSerializer.SerializeToElement(block, contentType)),
        ];

        return new McpCallResult(content, result.StructuredContent?.Clone(), result.IsError == true);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await _client.DisposeAsync().ConfigureAwait(false);
    }
}
