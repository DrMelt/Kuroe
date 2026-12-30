using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Platform;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tests;

/// <summary>MCP 运行准备层的错误构造：连接与冲突错误带出错误码与作用域定位。</summary>
public sealed class McpRuntimeErrorsTests
{
    [Fact(DisplayName = "连接错误带 MCP 作用域与服务名定位")]
    public void ConnectReportsScopeAndServer()
    {
        ErrorOr.Error error = McpRuntimeErrors.Connect("files", "连不上");

        Assert.Equal(ErrorCodes.ToolInvalid, error.Code);
        Assert.Equal(McpRuntimeErrors.Scope, error.Metadata?["scope"]);
        Assert.Equal("files", error.Metadata?["server"]);
    }

    [Fact(DisplayName = "路径与调用名冲突错误使用工具配置错误码")]
    public void DuplicateAndConflictUseToolErrorCodes()
    {
        Assert.Equal(ErrorCodes.ToolDuplicate, McpRuntimeErrors.Duplicate("mcp/files/read").Code);
        Assert.Equal(ErrorCodes.ToolCallName, McpRuntimeErrors.CallNameConflict("mcp_files_read", ["a", "b"]).Code);
    }

    [Fact(DisplayName = "工作目录解析错误带 MCP 作用域与服务名定位")]
    public void WorkingDirectoryReportsScopeAndServer()
    {
        ErrorOr.Error error = McpRuntimeErrors.WorkingDirectory("files", "越界");

        Assert.Equal(ErrorCodes.ToolInvalid, error.Code);
        Assert.Equal(McpRuntimeErrors.Scope, error.Metadata?["scope"]);
        Assert.Equal("files", error.Metadata?["server"]);
    }
}
