using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>页面标识的拼法与解析：动态下级页的标识携带定位所需的任务号、执行号、流程名或设置项路径，
/// 内容来源据此认出该页，页面名另给标题。</summary>
internal static class PageKeys
{
    /// <summary>提交任务页的标识。</summary>
    public const string SubmitTask = "提交任务";

    /// <summary>过程记录只读页的标识前缀。</summary>
    public const string RecordsPrefix = "records:";

    /// <summary>节点树只读页的标识前缀。</summary>
    public const string TreeNodePrefix = "tree:";

    /// <summary>执行详情页的标识前缀。</summary>
    public const string ExecutionPrefix = "execution:";

    /// <summary>流程详情页的标识前缀。</summary>
    public const string FlowPrefix = "flow:";

    /// <summary>设置项编辑页的标识前缀。</summary>
    public const string SettingPrefix = "setting:";

    /// <summary>提供商详情页的标识前缀。</summary>
    public const string ProviderPrefix = "provider:";

    /// <summary>添加提供商表单页的标识。</summary>
    public const string AddProvider = "provider-add";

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
    public static string Records(TaskId task) => $"{RecordsPrefix}{task.Value}";

    /// <summary>流程详情页的标识：流程名与实现标识，实现标识为空时留空段。</summary>
    /// <param name="name">流程名。</param>
    /// <param name="implementation">流程实现标识，没有时为空。</param>
    public static string Flow(string name, string? implementation) =>
        $"{FlowPrefix}{name}|{implementation ?? string.Empty}";

    /// <summary>设置项编辑页的标识。</summary>
    /// <param name="path">设置项的规范路径。</param>
    public static string Setting(string path) => $"{SettingPrefix}{path}";

    /// <summary>提供商详情页的标识。</summary>
    /// <param name="name">提供商名称。</param>
    public static string Provider(string name) => $"{ProviderPrefix}{name}";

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

    /// <summary>解析流程详情页的标识，缺少分隔记号时为空。</summary>
    /// <param name="key">页面标识。</param>
    /// <param name="name">解析出的流程名。</param>
    /// <param name="implementation">解析出的实现标识，该段为空时为空串。</param>
    public static bool TryFlow(string key, out string name, out string implementation)
    {
        name = string.Empty;
        implementation = string.Empty;
        if (!key.StartsWith(FlowPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        string rest = key[FlowPrefix.Length..];
        int separator = rest.IndexOf('|', StringComparison.Ordinal);
        if (separator < 0)
        {
            return false;
        }

        name = rest[..separator];
        implementation = rest[(separator + 1)..];

        return name.Length > 0;
    }

    /// <summary>带前缀的标识里携带的余下文本，前缀不符时为空。</summary>
    /// <param name="key">页面标识。</param>
    /// <param name="prefix">标识前缀。</param>
    public static string? RestOf(string key, string prefix) =>
        key.StartsWith(prefix, StringComparison.Ordinal) ? key[prefix.Length..] : null;

    /// <summary>取只读页标识里携带的任务键，前缀不符时为空。</summary>
    /// <param name="key">页面标识。</param>
    /// <param name="prefix">只读页标识前缀。</param>
    public static string? TaskKeyOf(string key, string prefix) => RestOf(key, prefix);
}