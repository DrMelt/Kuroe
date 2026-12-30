using System.Text.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;

/// <summary>一次 MCP 工具调用的结果：内容块、可选的结构化内容与错误标记。</summary>
/// <param name="Content">内容块按 SDK 默认序列化形状保留为 JSON 元素。</param>
/// <param name="StructuredContent">结构化内容，服务端未给出时为空。</param>
/// <param name="IsError">服务端是否把这次调用标记为错误。</param>
public sealed record McpCallResult(
    IReadOnlyList<JsonElement> Content,
    JsonElement? StructuredContent,
    bool IsError);
