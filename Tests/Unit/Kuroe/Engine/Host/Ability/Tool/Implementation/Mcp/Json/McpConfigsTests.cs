using ErrorOr;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Platform;
using Kuroe.TestSupport;
using ModelContextProtocol.Client;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json.Tests;

/// <summary>MCP 配置解析：合法 stdio 与 http 定义、默认值、一次给出全部错误与读取失败。</summary>
public sealed class McpConfigsTests
{
    private const string Workspace = "/workspace";

    [Fact(DisplayName = "解析 stdio 服务并给出默认值")]
    public void ParseStdioServer()
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse("""
            {
              // 注释与尾逗号可读
              "Servers": [
                {
                  "Name": "files",
                  "Transport": "stdio",
                  "Command": "npx",
                  "Arguments": ["-y", "server"],
                  "WorkingDirectory": "sub",
                  "Environment": { "TOKEN": "x" },
                }
              ],
            }
            """, Workspace, "mcp.json");

        Assert.False(parsed.IsError, string.Join("；", parsed.Errors));
        McpServerDefinition server = Assert.Single(parsed.Value);
        Assert.Equal("files", server.Name);
        Assert.Equal(McpTransportKind.Stdio, server.Transport);
        Assert.Equal("npx", server.Command);
        Assert.Equal(["-y", "server"], server.Arguments);
        Assert.Equal("sub", server.WorkingDirectory);
        Assert.Equal([PathVariables.RootName], server.WorkingDirectoryVariables);
        Assert.False(server.InheritEnvironment);
        Assert.Equal(TimeSpan.FromSeconds(5), server.ShutdownTimeout);
        Assert.Equal("x", server.Environment["TOKEN"]);
    }

    [Fact(DisplayName = "省略工作目录时定义不解析路径，由执行期取任务工作目录")]
    public void StdioWorkingDirectoryOmittedIsNullAndResolvedAtExecution()
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse("""
            { "Servers": [ { "Name": "files", "Transport": "stdio", "Command": "npx" } ] }
            """, Workspace, "mcp.json");

        Assert.False(parsed.IsError, string.Join("；", parsed.Errors));
        McpServerDefinition server = Assert.Single(parsed.Value);
        Assert.Null(server.WorkingDirectory);
        Assert.Equal([PathVariables.RootName], server.WorkingDirectoryVariables);
    }

    [Fact(DisplayName = "工作目录模板保留原文并声明 root 与占位符变量")]
    public void WorkingDirectoryTemplateDeclaresRootAndPlaceholders()
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse("""
            {
              "Servers": [
                { "Name": "files", "Transport": "stdio", "Command": "npx", "WorkingDirectory": "{root}/{project}/src/{root}" }
              ]
            }
            """, Workspace, "mcp.json");

        Assert.False(parsed.IsError, string.Join("；", parsed.Errors));
        McpServerDefinition server = Assert.Single(parsed.Value);
        Assert.Equal("{root}/{project}/src/{root}", server.WorkingDirectory);
        Assert.Equal([PathVariables.RootName, "project"], server.WorkingDirectoryVariables);
    }

    [Fact(DisplayName = "工作目录模板占位符名不合法时报告错误")]
    public void InvalidWorkingDirectoryPlaceholderIsRejected()
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse("""
            {
              "Servers": [
                { "Name": "files", "Transport": "stdio", "Command": "npx", "WorkingDirectory": "{bad name}/src" }
              ]
            }
            """, Workspace, "mcp.json");

        parsed.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Contains(parsed.Errors, error => error.Description.Contains("WorkingDirectory 的占位符不合法", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("bad name", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "不含变量的绝对工作目录越出工作区时报告配置错误")]
    public void AbsoluteWorkingDirectoryOutsideTheWorkspaceIsRejected()
    {
        string workspace = FixedTestRoot.Of("mcp-config-workspace");
        string outside = FixedTestRoot.Of("mcp-config-outside");

        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse($$"""
            {
              "Servers": [
                { "Name": "files", "Transport": "stdio", "Command": "npx", "WorkingDirectory": "{{outside}}" }
              ]
            }
            """, workspace, "mcp.json");

        parsed.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Contains(parsed.Errors, error => error.Description.Contains("不是工作区内的合法路径", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "解析 http 服务并给出默认值")]
    public void ParseHttpServer()
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse("""
            {
              "Servers": [
                {
                  "Name": "remote",
                  "Transport": "Http",
                  "Endpoint": "https://example.invalid/mcp",
                  "TransportMode": "streamableHttp",
                  "Headers": { "Authorization": "Bearer x" },
                  "ConnectionTimeoutSeconds": 12,
                  "TimeoutSeconds": 7
                }
              ]
            }
            """, Workspace, "mcp.json");

        Assert.False(parsed.IsError, string.Join("；", parsed.Errors));
        McpServerDefinition server = Assert.Single(parsed.Value);
        Assert.Equal(McpTransportKind.Http, server.Transport);
        Assert.Equal(new Uri("https://example.invalid/mcp"), server.Endpoint);
        Assert.Equal(HttpTransportMode.StreamableHttp, server.TransportMode);
        Assert.Equal("Bearer x", server.Headers["Authorization"]);
        Assert.Equal(TimeSpan.FromSeconds(12), server.ConnectionTimeout);
        Assert.Equal(7, server.TimeoutSeconds);
    }

    [Fact(DisplayName = "JSON 非法时给出格式错误码")]
    public void InvalidJsonReportsFormat()
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse("{", Workspace, "mcp.json");

        parsed.AssertErrorCode(ErrorCodes.ToolFormat);
    }

    [Fact(DisplayName = "服务定义非法时一次给出全部错误")]
    public void InvalidDefinitionsReportAllErrors()
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse("""
            {
              "Servers": [
                null,
                { "Name": "", "Transport": "stdio" },
                { "Name": "bad name", "Transport": "stdio", "Command": "x" },
                { "Name": "same", "Transport": "stdio", "Command": "" },
                { "Name": "SAME", "Transport": "stdio", "Command": "x" },
                { "Name": "web", "Transport": "http", "Endpoint": "ftp://x", "TransportMode": "x", "ConnectionTimeoutSeconds": 0, "Command": "x" },
                { "Name": "bad", "Transport": "pipe" },
                { "Name": "std", "Transport": "stdio", "Command": "x", "WorkingDirectory": "{bad name}/out", "ShutdownTimeoutSeconds": 0, "Arguments": [null], "Endpoint": "http://x" },
                { "Name": "ok", "Transport": "http", "Endpoint": "http://localhost:1", "TimeoutSeconds": 0 }
              ]
            }
            """, Workspace, "mcp.json");

        parsed.AssertErrorCode(ErrorCodes.ToolInvalid);
        Assert.Contains(parsed.Errors, error => error.Description.Contains("服务条目是 null", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("服务名不能为空", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("只能写字母、数字、下划线与连字符", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("服务名重复", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("Endpoint ftp://x", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("TransportMode", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("ConnectionTimeoutSeconds", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("Transport 只能是", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("WorkingDirectory 的占位符不合法", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("ShutdownTimeoutSeconds", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("Arguments 不能含 null", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("stdio 服务不能设置 Endpoint", StringComparison.Ordinal));
        Assert.Contains(parsed.Errors, error => error.Description.Contains("TimeoutSeconds", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "服务名与工作目录都通过校验时得到合法定义")]
    public void ValidStdioWithAbsoluteWorkingDirectory()
    {
        ErrorOr<IReadOnlyList<McpServerDefinition>> parsed = McpConfigs.Parse("""
            {
              "Servers": [
                { "Name": "ok", "Transport": "stdio", "Command": "cmd", "WorkingDirectory": "/workspace/inner", "InheritEnvironment": true, "ShutdownTimeoutSeconds": 3 }
              ]
            }
            """, Workspace, "mcp.json");

        Assert.False(parsed.IsError, string.Join("；", parsed.Errors));
        McpServerDefinition server = Assert.Single(parsed.Value);
        Assert.Equal("/workspace/inner", server.WorkingDirectory);
        Assert.True(server.InheritEnvironment);
        Assert.Equal(TimeSpan.FromSeconds(3), server.ShutdownTimeout);
    }
}
