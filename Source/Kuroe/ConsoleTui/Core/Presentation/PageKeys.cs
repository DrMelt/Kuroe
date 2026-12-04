using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>页面标识的拼法与解析：动态下级页的标识携带定位所需的任务号或执行号，
/// 内容来源据此认出该页，页面名另给标题。</summary>
internal static class PageKeys
{
    /// <summary>过程记录只读页的标识前缀。</summary>
    public const string JournalPrefix = "journal:";

    /// <summary>节点树只读页的标识前缀。</summary>
    public const string TreeNodePrefix = "tree:";

    /// <summary>执行详情页的标识前缀。</summary>
    public const string ExecutionPrefix = "execution:";

    /// <summary>任务概览页的标识：完整任务键。</summary>
    /// <param name="task">任务号。</param>
    public static string Task(TaskId task) => task.Value;

    /// <summary>执行详情页的标识。</summary>
    /// <param name="execution">执行号。</param>
    public static string Execution(ExecutionId execution) => $"{ExecutionPrefix}{execution.Value}";

    /// <summary>节点树只读页的标识。</summary>
    /// <param name="task">任务号。</param>
    public static string TreeNode(TaskId task) => $"{TreeNodePrefix}{task.Value}";

    /// <summary>过程记录只读页的标识。</summary>
    /// <param name="task">任务号。</param>
    public static string Journal(TaskId task) => $"{JournalPrefix}{task.Value}";

    /// <summary>解析执行详情页的标识。</summary>
    /// <param name="key">页面标识。</param>
    /// <param name="execution">解析出的执行号。</param>
    public static bool TryExecution(string key, out ExecutionId execution)
    {
        execution = default;
        if (!key.StartsWith(ExecutionPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(key[ExecutionPrefix.Length..], out int value))
        {
            return false;
        }

        execution = new ExecutionId(value);

        return true;
    }

    /// <summary>取只读页标识里携带的任务键，前缀不符时为空。</summary>
    /// <param name="key">页面标识。</param>
    /// <param name="prefix">只读页标识前缀。</param>
    public static string? TaskKeyOf(string key, string prefix) =>
        key.StartsWith(prefix, StringComparison.Ordinal) ? key[prefix.Length..] : null;
}