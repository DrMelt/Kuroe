using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Platform;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tests;

/// <summary>MCP 服务建立装载期契约：stdio 服务为子树契约且 root 可省略，http 服务不建立契约。</summary>
public sealed class McpToolContractsTests
{
    [Fact(DisplayName = "stdio 服务契约包含 root 与工作目录占位符")]
    public void StdioServerContractDeclaresRootAndPlaceholders()
    {
        McpServerDefinition server = new("files", McpTransportKind.Stdio)
        {
            WorkingDirectory = "{project}/src",
        };

        ToolContract contract = Assert.Single(McpToolContracts.Create([server]));

        Assert.Equal("mcp/files", contract.Path);
        Assert.True(contract.Subtree);
        Assert.Equal([PathVariables.RootName, "project"], contract.Variables);
        Assert.Equal([PathVariables.RootName], contract.OptionalVariables);
    }

    [Fact(DisplayName = "工作目录省略时契约只声明可省略的 root")]
    public void StdioServerWithoutWorkingDirectoryDeclaresOnlyOptionalRoot()
    {
        McpServerDefinition server = new("files", McpTransportKind.Stdio);

        ToolContract contract = Assert.Single(McpToolContracts.Create([server]));

        Assert.Equal([PathVariables.RootName], contract.Variables);
        Assert.Equal([PathVariables.RootName], contract.OptionalVariables);
    }

    [Fact(DisplayName = "http 服务不建立工具契约")]
    public void HttpServerHasNoContract()
    {
        McpServerDefinition server = new("remote", McpTransportKind.Http);

        Assert.Empty(McpToolContracts.Create([server]));
    }
}
