using Kuroe.Kernel.Execution.Contract.Data;
using Xunit;

namespace Kuroe.Kernel.Execution.Contract.Tests;

/// <summary>执行数据：格式名非空白且唯一，负载非 null，条目复制后不随调用方变化。</summary>
public sealed class ExecutionDataTests
{
    [Fact(DisplayName = "按载荷顺序建立执行数据")]
    public void PayloadsKeepTheGivenOrder()
    {
        ExecutionPayload first = new("test.data.v1", "{}");
        ExecutionPayload second = new("test.report.v1", "{}");
        ExecutionData data = ExecutionData.Of(first, second);

        Assert.Equal([first, second], data.Payloads);
        Assert.Equal(first, data.Find(first.Format));
        Assert.False(data.IsEmpty);
    }

    [Fact(DisplayName = "空执行数据没有载荷")]
    public void EmptyDataHasNoPayloads()
    {
        Assert.True(ExecutionData.Empty.IsEmpty);
        Assert.Empty(ExecutionData.Empty.Payloads);
    }

    [Fact(DisplayName = "拒绝空白格式")]
    public void BlankFormatIsRejected()
    {
        Assert.Throws<ArgumentException>(() => ExecutionData.Of(new ExecutionPayload(" ", "{}")));
    }

    [Fact(DisplayName = "拒绝重复格式")]
    public void DuplicateFormatIsRejected()
    {
        Assert.Throws<ArgumentException>(() => ExecutionData.Of(
            new ExecutionPayload("test.data.v1", "{}"),
            new ExecutionPayload("test.data.v1", "{}")));
    }

    [Fact(DisplayName = "拒绝空载荷条目与空负载")]
    public void NullEntryAndNullPayloadAreRejected()
    {
        Assert.ThrowsAny<ArgumentException>(() => new ExecutionData([null!]));
        Assert.ThrowsAny<ArgumentException>(() => ExecutionData.Of(new ExecutionPayload("test.data.v1", null!)));
    }

    [Fact(DisplayName = "条目复制后不随来源变化")]
    public void PayloadsAreCopiedFromTheSource()
    {
        List<ExecutionPayload> source = [new("test.data.v1", "{}")];
        ExecutionData data = new(source);

        source.Add(new ExecutionPayload("test.report.v1", "{}"));

        Assert.Equal("test.data.v1", Assert.Single(data.Payloads).Format);
    }
}
