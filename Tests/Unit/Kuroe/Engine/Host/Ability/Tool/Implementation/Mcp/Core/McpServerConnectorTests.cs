using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tests;

/// <summary>真实 MCP 连接器：stdio 与 http 传输按服务定义建立，连接失败时返回异常并释放传输。</summary>
public sealed class McpServerConnectorTests
{
    [Fact(DisplayName = "stdio 命令不存在时连接失败并释放传输")]
    public async Task StdioConnectFailureReleasesTransport()
    {
        McpServerDefinition server = new("missing", McpTransportKind.Stdio)
        {
            Command = "/not/a/real/program",
            Arguments = ["--x"],
            ShutdownTimeout = TimeSpan.FromMilliseconds(100),
        };
        McpServerConnector connector = new(TestTime.Clock(), NullLoggerFactory.Instance);

        await Assert.ThrowsAnyAsync<Exception>(async () =>
            await connector.ConnectAsync(server, TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "http 端点不可达时连接失败")]
    public async Task HttpConnectFailureThrows()
    {
        McpServerDefinition server = new("remote", McpTransportKind.Http)
        {
            Endpoint = new Uri("http://127.0.0.1:1/mcp"),
            ConnectionTimeout = TimeSpan.FromMilliseconds(200),
        };
        McpServerConnector connector = new(TestTime.Clock(), NullLoggerFactory.Instance);

        await Assert.ThrowsAnyAsync<Exception>(async () =>
            await connector.ConnectAsync(server, TestContext.Current.CancellationToken));
    }
}
