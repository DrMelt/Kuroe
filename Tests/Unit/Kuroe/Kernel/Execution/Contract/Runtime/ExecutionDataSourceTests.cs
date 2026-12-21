using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Xunit;

namespace Kuroe.Kernel.Execution.Contract.Tests.Runtime;

/// <summary>执行数据来源：初始只带未记录报告，可按报告、自定义与恢复数据分别写入，内容变化才通知。</summary>
public sealed class ExecutionDataSourceTests
{
    private static readonly ExecutorIdentity Executor = new("test.executor");

    [Fact(DisplayName = "初始数据带来源身份与未记录报告")]
    public void TheInitialDataCarriesTheSourceIdentityAndTheNotRecordedReport()
    {
        ExecutionDataSource source = new(Executor);

        Assert.Equal(Executor, source.Executor);
        Assert.False(source.Data.IsReportRecorded);
        Assert.Equal(ExecutionData.NotRecordedReportFormat, source.Data.Report!.Format);
        Assert.Null(source.Data.Custom);
        Assert.Null(source.Data.Restore);
    }

    [Fact(DisplayName = "发布报告后读取到新报告并触发通知")]
    public void PublishingAReportUpdatesTheDataAndNotifies()
    {
        ExecutionDataSource source = new(Executor);
        int changed = 0;
        source.DataChanged += () => changed++;
        ExecutionPayload report = new("test.report.v1", "{}");

        source.PublishReport(report);

        Assert.True(source.Data.IsReportRecorded);
        Assert.Equal(report, source.Data.Report);
        Assert.Equal(1, changed);
    }

    [Fact(DisplayName = "相同数据再次写入不通知")]
    public void PublishingTheSameDataDoesNotNotifyAgain()
    {
        ExecutionDataSource source = new(Executor);
        int changed = 0;
        source.DataChanged += () => changed++;
        ExecutionPayload report = new("test.report.v1", "{}");
        source.PublishReport(report);

        source.PublishReport(report with { });

        Assert.Equal(1, changed);
    }

    [Fact(DisplayName = "自定义与恢复数据分别写入同一数据体")]
    public void CustomAndRestoreAreWrittenToTheSameData()
    {
        ExecutionDataSource source = new(Executor);
        source.SetCustom(new ExecutionPayload("test.data.v1", "{}"));
        source.SetRestore(new ExecutionPayload("test.restore.v1", "{}"));

        Assert.Equal("test.data.v1", source.Data.Custom?.Format);
        Assert.Equal("test.restore.v1", source.Data.Restore?.Format);
        Assert.True(source.Data.HasRestore);
    }
}
