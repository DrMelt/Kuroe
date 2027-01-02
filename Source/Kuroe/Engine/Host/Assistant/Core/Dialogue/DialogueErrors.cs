using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Assistant.Dialogue;

/// <summary>对话会话操作错误。</summary>
internal static class DialogueErrors
{
    /// <summary>会话正在执行一轮，不能同时发送。</summary>
    public static Error Busy(TaskId id) =>
        Error.Conflict(DialogueErrorCodes.Busy, $"{id} 正在执行，等本轮结束后再发送。");

    /// <summary>会话没有停止执行，不能删除。</summary>
    public static Error DeleteBusy(TaskId id) =>
        Error.Conflict(DialogueErrorCodes.Delete, $"{id} 还有执行没有收口，稍后再试。");

    /// <summary>会话工具路径不合法。</summary>
    public static Error ToolPath(string path, string reason) =>
        Error.Validation(DialogueErrorCodes.Tools, $"工具路径 {path} 不合法：{reason}");
}
