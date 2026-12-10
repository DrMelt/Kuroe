using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Json;

/// <summary>工具配置层的错误构造。</summary>
public static class ToolConfigErrors
{
    /// <summary>读取配置失败。</summary>
    public static Error Read(string source, string message) =>
        Error.Failure(ErrorCodes.ToolRead, $"读取 {source} 失败：{message}");

    /// <summary>配置内容不是合法的 JSON 形状。</summary>
    public static Error Format(string message) => Error.Validation(ErrorCodes.ToolFormat, message);

    /// <summary>配置工具的路径与已注册工具重复。</summary>
    public static Error Duplicate(string path) =>
        Error.Validation(ErrorCodes.ToolDuplicate, $"配置工具 {path} 与已注册工具的路径重复。");

    /// <summary>两条路径的模型调用名相同，模型无法区分。</summary>
    public static Error CallNameConflict(string callName, IReadOnlyList<string> paths) =>
        Error.Validation(ErrorCodes.ToolDuplicate,
            $"路径 {string.Join(" 与 ", paths)} 的模型调用名都是 {callName}，模型无法区分。");
}