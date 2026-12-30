using System.Text.Json.Serialization;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;

/// <summary>MCP 工具 data 的 JSON 类型元数据。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(McpToolData))]
internal sealed partial class McpToolJson : JsonSerializerContext;
