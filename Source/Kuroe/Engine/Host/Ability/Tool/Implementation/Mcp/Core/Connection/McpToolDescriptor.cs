using System.Text.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;

/// <summary>服务端列出的一个 MCP 工具的协议描述。</summary>
/// <param name="Name">服务端给出的工具名。</param>
/// <param name="Description">工具说明，可能为空。</param>
/// <param name="InputSchema">模型输入 schema 的原始 JSON。</param>
/// <param name="OutputSchema">输出 schema 的原始 JSON，服务端未给出时为空。</param>
public sealed record McpToolDescriptor(
    string Name,
    string? Description,
    JsonElement InputSchema,
    JsonElement? OutputSchema);
