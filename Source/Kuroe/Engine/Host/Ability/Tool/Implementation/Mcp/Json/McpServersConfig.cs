using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json;

/// <summary>MCP 配置文档声明的服务定义配置段。</summary>
/// <param name="Servers">从配置文本解析出的 MCP 服务定义。</param>
public sealed record McpServersConfig(IReadOnlyList<McpServerDefinition> Servers) : IToolConfigSection;
