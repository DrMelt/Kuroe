using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Json;

/// <summary>命令工具条目的错误构造。错误元数据给出命令工具作用域与出错的工具路径或名称。</summary>
public static class CommandToolErrors
{
    /// <summary>命令工具作用域在元数据里的取值。</summary>
    public const string Scope = "command-tool";

    private const string ScopeKey = "scope";
    private const string ToolKey = "tool";

    /// <summary>命令工具定义本身不合规，按工具定位。</summary>
    public static Error Invalid(string tool, string message) =>
        Error.Validation(
            ErrorCodes.ToolInvalid,
            $"命令工具 {tool}：{message}",
            new Dictionary<string, object> { [ScopeKey] = Scope, [ToolKey] = tool });
}
