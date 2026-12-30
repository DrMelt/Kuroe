using System.Text.Json.Serialization;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json;

/// <summary>MCP 配置的 JSON 绑定。读法由源生成固定。</summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(McpConfigDto))]
[JsonSerializable(typeof(McpServerDto))]
internal sealed partial class McpConfigJson : JsonSerializerContext;
