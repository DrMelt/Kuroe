using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;

/// <summary>MCP 运行准备层的错误构造。错误码复用工具配置错误码。</summary>
public static class McpRuntimeErrors
{
    /// <summary>MCP 服务作用域在元数据里的取值。</summary>
    public const string Scope = "mcp";

    private const string ScopeKey = "scope";
    private const string ServerKey = "server";

    /// <summary>MCP 服务连接或发现工具失败。</summary>
    public static Error Connect(string server, string message) =>
        Error.Failure(
            ErrorCodes.ToolInvalid,
            $"MCP 服务 {server}：{message}",
            new Dictionary<string, object> { [ScopeKey] = Scope, [ServerKey] = server });

    /// <summary>MCP 服务工作目录解析失败。</summary>
    public static Error WorkingDirectory(string server, string message) =>
        Error.Validation(
            ErrorCodes.ToolInvalid,
            $"MCP 服务 {server}：{message}",
            new Dictionary<string, object> { [ScopeKey] = Scope, [ServerKey] = server });

    /// <summary>动态工具的路径与已注册工具重复。</summary>
    public static Error Duplicate(string path) =>
        Error.Validation(ErrorCodes.ToolDuplicate, $"配置工具 {path} 与已注册工具的路径重复。");

    /// <summary>两条动态路径的模型调用名相同，模型无法区分。</summary>
    public static Error CallNameConflict(string callName, IReadOnlyList<string> paths) =>
        Error.Validation(
            ErrorCodes.ToolCallName,
            $"路径 {string.Join(" 与 ", paths)} 的模型调用名都是 {callName}，模型无法区分。");
}
