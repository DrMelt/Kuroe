using ErrorOr;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json.Tests;

/// <summary>MCP 配置格式：格式标识为 mcp.json，解释出服务定义配置段且不产出配置工具，内容非法时给出错误。</summary>
public sealed class McpConfigFormatTests
{
    private const string Workspace = "/workspace";

    private readonly McpConfigFormat _format = new();

    [Fact(DisplayName = "格式标识为 mcp.json")]
    public void FormatIdIsMcpJson() => Assert.Equal("mcp.json", _format.Id);

    [Fact(DisplayName = "解释配置得到服务定义配置段")]
    public void ReadReturnsServersSection()
    {
        ErrorOr<ToolConfigContent> content = _format.Read(
            new ToolConfigDocument("mcp.json", "/workspace/.kuroe/config/mcp.json", """
                { "Servers": [ { "Name": "files", "Transport": "stdio", "Command": "npx" } ] }
                """),
            new ToolConfigContext(Workspace));

        Assert.False(content.IsError, string.Join("；", content.Errors));
        Assert.Empty(content.Value.Tools);
        McpServersConfig section = Assert.IsType<McpServersConfig>(Assert.Single(content.Value.Sections));
        McpServerDefinition server = Assert.Single(section.Servers);
        Assert.Equal("files", server.Name);
        Assert.Equal(McpTransportKind.Stdio, server.Transport);
    }

    [Fact(DisplayName = "解释非法配置时给出配置错误码")]
    public void ReadReportsErrors()
    {
        ErrorOr<ToolConfigContent> content = _format.Read(
            new ToolConfigDocument("mcp.json", "mcp.json", """{ "Servers": [ { "Name": "x", "Transport": "pipe" } ] }"""),
            new ToolConfigContext(Workspace));

        content.AssertErrorCode(ErrorCodes.ToolInvalid);
    }
}
