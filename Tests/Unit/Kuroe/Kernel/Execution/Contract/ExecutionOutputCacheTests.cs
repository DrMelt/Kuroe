using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Xunit;

namespace Kuroe.Kernel.Execution.Contract.Tests;

/// <summary>执行输出缓存：两段分开写入与取用，合并视图按端口名合到一起，同端口由后写入的值覆盖。</summary>
public sealed class ExecutionOutputCacheTests
{
    private static readonly ExecutionPortName Shared = new("正文");
    private static readonly ExecutionPortName Contract = new("结论");
    private static readonly ExecutionPortName Executor = new("固定");

    [Fact(DisplayName = "空缓存没有已产出端口")]
    public void EmptyCacheHasNoProducedPorts()
    {
        Assert.Empty(ExecutionOutputCache.Empty.Produced);
        Assert.Empty(ExecutionOutputCache.Empty.OutputsOf(ExecutionOutputOrigin.Contract));
        Assert.Empty(ExecutionOutputCache.Empty.OutputsOf(ExecutionOutputOrigin.Executor));
    }

    [Fact(DisplayName = "两段按段写入并按段取用")]
    public void SectionsAreWrittenAndReadSeparately()
    {
        ExecutionOutputCache cache = ExecutionOutputCache.Empty
            .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(Contract, "完成", false)])
            .WriteTo(ExecutionOutputOrigin.Executor, [new ExecutionOutputValue(Executor, "常量")]);

        ExecutionOutputValue submitted = cache.OutputsOf(ExecutionOutputOrigin.Contract)[Contract];
        ExecutionOutputValue produced = cache.OutputsOf(ExecutionOutputOrigin.Executor)[Executor];

        Assert.Equal("完成", submitted.Text);
        Assert.False(submitted.Fires);
        Assert.Equal("常量", produced.Text);
        Assert.DoesNotContain(Executor, cache.OutputsOf(ExecutionOutputOrigin.Contract).Keys);
        Assert.DoesNotContain(Contract, cache.OutputsOf(ExecutionOutputOrigin.Executor).Keys);
    }

    [Fact(DisplayName = "合并视图给出全部已产出端口")]
    public void ProducedViewMergesBothSections()
    {
        ExecutionOutputCache cache = ExecutionOutputCache.Empty
            .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(Contract, "完成")])
            .WriteTo(ExecutionOutputOrigin.Executor, [new ExecutionOutputValue(Executor, "常量")]);

        Assert.Equal(2, cache.Produced.Count);
        Assert.True(cache.Produced.ContainsKey(Contract));
        Assert.True(cache.Produced.ContainsKey(Executor));
    }

    [Fact(DisplayName = "同一端口再次写入由后写入的值覆盖")]
    public void WritingTheSamePortOverwrites()
    {
        ExecutionOutputCache cache = ExecutionOutputCache.Empty
            .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(Contract, "旧值")])
            .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(Contract, "新值", false)]);

        Assert.Single(cache.Produced);
        Assert.Equal("新值", cache.Produced[Contract].Text);
        Assert.False(cache.Produced[Contract].Fires);
    }

    [Fact(DisplayName = "写入返回新的缓存且不改动原缓存")]
    public void WritingReturnsANewCache()
    {
        ExecutionOutputCache empty = ExecutionOutputCache.Empty;

        ExecutionOutputCache written = empty.WriteTo(
            ExecutionOutputOrigin.Executor,
            [new ExecutionOutputValue(Executor, "常量")]);

        Assert.Empty(empty.Produced);
        Assert.Single(written.Produced);
        Assert.NotSame(empty, written);
    }

    [Fact(DisplayName = "合并视图在两段同名时取契约段的值")]
    public void ProducedViewPrefersTheContractSection()
    {
        ExecutionOutputCache cache = ExecutionOutputCache.Empty
            .WriteTo(ExecutionOutputOrigin.Executor, [new ExecutionOutputValue(Shared, "执行器", false)])
            .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(Shared, "契约")]);

        Assert.Equal("契约", cache.Produced[Shared].Text);
        Assert.True(cache.Produced[Shared].Fires);
        Assert.Equal("执行器", cache.OutputsOf(ExecutionOutputOrigin.Executor)[Shared].Text);
    }
}