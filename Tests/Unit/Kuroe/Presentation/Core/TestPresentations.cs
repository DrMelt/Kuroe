using ErrorOr;
using Kuroe.Application.Contract;

namespace Kuroe.Presentation.Tests;

/// <summary>执行报告替身：按用例给出的一份已解码执行报告，其余字段取固定值。
/// 用例只关心页面段与命令，执行器数据由这一份报告代表。</summary>
internal static class TestPresentations
{
    /// <summary>供页面取用的一份报告，含一个字段与一行说明。</summary>
    public static ExecutionReportData SectionOfPage { get; } = new(
        TaskSnapshots.Executor,
        "test",
        ExecutionReportPhase.Succeeded,
        [new ExecutionReportField("stage", new ExecutionReportValue.Text("成功"))],
        "样例执行信息。");

    /// <summary>报告解码成功的执行快照。</summary>
    public static ExecutionReportView OfPage() => ExecutionReportView.Of(SectionOfPage);

    /// <summary>带消息输入呈现的执行报告：种类为 llm。</summary>
    public static ExecutionReportView Messages() => ExecutionReportView.Of(
        new ExecutionReportData(
            TaskSnapshots.Executor,
            "llm",
            ExecutionReportPhase.Succeeded,
            [new ExecutionReportField("model", new ExecutionReportValue.Text("示例模型"))],
            null));

    /// <summary>报告解码失败的结果。</summary>
    public static ExecutionReportView Missing() =>
        ExecutionReportView.Failed([Error.Failure("ExecutionReport.Provider", "执行器没有登记执行报告解码器。")]);
}
