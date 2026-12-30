using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json;

/// <summary>MCP 配置解析层的错误构造。错误码复用工具配置错误码。</summary>
public static class McpConfigErrors
{
    /// <summary>MCP 服务作用域在元数据里的取值。</summary>
    public const string Scope = "mcp";

    private const string ScopeKey = "scope";
    private const string ServerKey = "server";

    /// <summary>MCP 配置内容不是合法的 JSON 形状。</summary>
    public static Error Format(string message) =>
        Error.Validation(ErrorCodes.ToolFormat, message);

    /// <summary>MCP 服务定义本身不合规，按服务名定位。</summary>
    public static Error Invalid(string server, string message) =>
        Error.Validation(
            ErrorCodes.ToolInvalid,
            $"MCP 服务 {server}：{message}",
            new Dictionary<string, object> { [ScopeKey] = Scope, [ServerKey] = server });
}
