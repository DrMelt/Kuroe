using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json;

/// <summary>MCP 配置格式的注册入口。</summary>
public static class McpToolConfigs
{
    /// <summary>把 MCP 的配置格式注册进注册表。</summary>
    public static void RegisterInto(ToolConfigFormats formats) => formats.Register(new McpConfigFormat());
}
