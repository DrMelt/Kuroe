using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Console.Presentation;

/// <summary>提交任务的流程选择与开始输入文案：流程表格的列与行、开始输入的提交提示。</summary>
internal static class SubmitLines
{
    /// <summary>开始输入表单的提交提示。</summary>
    public const string Hint = "F2 或 Ctrl+Enter 提交，Tab 切换字段。";

    /// <summary>流程选择表格的列。</summary>
    public static IReadOnlyList<string> Columns { get; } = ["流程", "引擎", "执行节点", "容器"];

    /// <summary>流程选择表格的一行。</summary>
    /// <param name="template">流程模板。</param>
    public static IReadOnlyList<string> Cells(FlowTemplateView template) =>
    [
        template.Name,
        template.Engine is { Length: > 0 } engine ? engine : "—",
        $"{template.Steps.Count}",
        $"{template.Groups.Count}",
    ];
}