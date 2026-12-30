using ErrorOr;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json;

/// <summary>MCP 配置格式的解释：把 mcp.json 解释成 MCP 服务定义配置段，不产出配置工具。</summary>
public sealed class McpConfigFormat : IToolConfigFormat
{
    /// <summary>本格式的标识，配置目录下同名的文件承载该格式。</summary>
    public string Id => "mcp.json";

    /// <summary>解释一份 MCP 配置，得到 MCP 服务定义配置段。</summary>
    public ErrorOr<ToolConfigContent> Read(ToolConfigDocument document, ToolConfigContext context)
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> servers =
            McpConfigs.Parse(document.Text, context.WorkDirectory, document.Source);

        if (servers.IsError)
        {
            return servers.ErrorsOrEmptyList;
        }

        return new ToolConfigContent([], [new McpServersConfig(servers.Value)]);
    }
}
