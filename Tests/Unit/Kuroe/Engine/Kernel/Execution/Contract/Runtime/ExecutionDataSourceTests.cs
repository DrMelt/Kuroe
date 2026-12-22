using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Xunit;

namespace Kuroe.Kernel.Execution.Contract.Tests.Runtime;

/// <summary>执行数据来源：初始没有数据，按执行实现给出的格式写入、替换与移除，内容变化才通知。</summary>
public sealed class ExecutionDataSourceTests
{
    private static readonly ExecutorIdentity Executor = new("test.executor");

    [Fact(DisplayName = "初始数据带来源身份且没有载荷")]
    public void TheInitialDataCarriesTheSourceIdentityWithoutPayloads()
    {
        ExecutionDataSource source = new(Executor);

        Assert.Equal(Executor, source.Executor);
        Assert.True(source.Data.IsEmpty);
        Assert.Empty(source.Data.Payloads);
    }

    [Fact(DisplayName = "写入载荷后读取到新数据并触发通知")]
    public void PuttingAPayloadUpdatesTheDataAndNotifies()
    {
        ExecutionDataSource source = new(Executor);
        int changed = 0;
        source.DataChanged += () => changed++;
        ExecutionPayload payload = new("test.report.v1", "{}");

        source.Put(payload);

        Assert.Equal(payload, source.Data.Find(payload.Format));
        Assert.Equal(1, changed);
    }

    [Fact(DisplayName = "相同数据再次写入不通知")]
    public void PuttingTheSamePayloadDoesNotNotifyAgain()
    {
        ExecutionDataSource source = new(Executor);
        int changed = 0;
        source.DataChanged += () => changed++;
        ExecutionPayload payload = new("test.report.v1", "{}");
        source.Put(payload);

        source.Put(payload with { });

        Assert.Equal(1, changed);
    }

    [Fact(DisplayName = "不同格式的载荷写入同一数据并按格式查找")]
    public void PayloadsOfDifferentFormatsLiveInTheSameData()
    {
        ExecutionDataSource source = new(Executor);
        source.Put(new ExecutionPayload("test.data.v1", "{}"));
        source.Put(new ExecutionPayload("test.restore.v1", "{}"));

        Assert.Equal("test.data.v1", source.Data.Find("test.data.v1")?.Format);
        Assert.Equal("test.restore.v1", source.Data.Find("test.restore.v1")?.Format);
        Assert.Equal(2, source.Data.Payloads.Count);
    }

    [Fact(DisplayName = "移除载荷后数据不再含该格式")]
    public void RemovingAPayloadDropsTheFormat()
    {
        ExecutionDataSource source = new(Executor);
        source.Put(new ExecutionPayload("test.data.v1", "{}"));
        int changed = 0;
        source.DataChanged += () => changed++;

        source.Remove("test.data.v1");

        Assert.Null(source.Data.Find("test.data.v1"));
        Assert.Equal(1, changed);
        source.Remove("test.data.v1");
        Assert.Equal(1, changed);
    }

    [Fact(DisplayName = "载荷序列相同的数据相等")]
    public void DataWithTheSamePayloadSequenceIsEqual()
    {
        ExecutionData left = ExecutionData.Of(
            new ExecutionPayload("test.data.v1", "{}"),
            new ExecutionPayload("test.report.v1", "{}"));
        ExecutionData right = new(
        [
            new ExecutionPayload("test.data.v1", "{}"),
            new ExecutionPayload("test.report.v1", "{}"),
        ]);

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.NotEqual(left, ExecutionData.Of(new ExecutionPayload("test.data.v1", "{}")));
    }
}
