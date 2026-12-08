using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Report;
using Xunit;

namespace Kuroe.Kernel.Execution.Shared.Tests.Report;

/// <summary>执行器报告来源：初始报告带来源身份，发布只接受同一身份的报告，报告变化触发通知。</summary>
public sealed class ExecutionReportSourceTests
{
    private static readonly ExecutorIdentity Executor = new("test.executor");
    private static readonly ExecutorIdentity Other = new("test.executor.other");

    [Fact(DisplayName = "初始报告带来源身份且为未记录")]
    public void The_initial_report_is_not_recorded_with_the_source_identity()
    {
        ExecutionReportSource source = new(Executor);

        Assert.False(source.Report.IsRecorded);
        Assert.Equal(Executor, source.Report.Executor);
        Assert.Equal(ExecutionReport.NotRecordedFormat, source.Report.Format);
    }

    [Fact(DisplayName = "发布另一执行器的报告被拒绝且当前报告不变")]
    public void Publishing_a_report_from_another_executor_is_rejected()
    {
        ExecutionReportSource source = new(Executor);
        ExecutionReport report = new(Other, "test.report.v1", "{}");

        Assert.Throws<InvalidOperationException>(() => source.Publish(report));
        Assert.False(source.Report.IsRecorded);
        Assert.Equal(Executor, source.Report.Executor);
    }

    [Fact(DisplayName = "发布同一执行器的报告后读取到新报告并触发通知")]
    public void Publishing_a_matching_report_updates_the_report_and_notifies()
    {
        ExecutionReportSource source = new(Executor);
        int changed = 0;
        source.ReportChanged += () => changed++;
        ExecutionReport report = new(Executor, "test.report.v1", "{}");

        source.Publish(report);

        Assert.True(source.Report.IsRecorded);
        Assert.Equal(report, source.Report);
        Assert.Equal(1, changed);
    }
}