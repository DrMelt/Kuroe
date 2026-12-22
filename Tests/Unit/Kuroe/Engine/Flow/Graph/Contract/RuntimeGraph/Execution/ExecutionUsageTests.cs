using Xunit;
using ExecutionUsage = Kuroe.Kernel.Execution.Contract.Usage.ExecutionUsage;
using TokenUsage = Kuroe.Kernel.Execution.Contract.Usage.TokenUsage;

namespace Kuroe.Flow.Graph.Contract.Tests.RuntimeGraph.Execution;

/// <summary>模型请求用量值对象：计数、缺失与合并规则。</summary>
public sealed class ExecutionUsageTests
{
    [Fact(DisplayName = "没有用量的请求计为缺失")]
    public void ARequestWithoutUsageIsCountedAsMissing()
    {
        ExecutionUsage usage = ExecutionUsage.None.BeginRequest().CompleteRequest(null);

        Assert.Equal(1, usage.RequestCount);
        Assert.Equal(1, usage.RequestsWithoutUsage);
        Assert.False(usage.Tokens.Known);
    }

    [Fact(DisplayName = "请求累加用量与次数")]
    public void RequestsAddUsageAndCounts()
    {
        ExecutionUsage usage = ExecutionUsage.None
            .BeginRequest()
            .CompleteRequest(new TokenUsage(100, 20, 120, 80, 5))
            .BeginRequest()
            .CompleteRequest(new TokenUsage(50, 10, 60, 10, 1));

        Assert.Equal(2, usage.RequestCount);
        Assert.Equal(0, usage.RequestsWithoutUsage);
        Assert.Equal(150, usage.Tokens.Input);
        Assert.Equal(30, usage.Tokens.Output);
        Assert.Equal(180, usage.Tokens.Total);
        Assert.Equal(90, usage.Tokens.CachedInput);
        Assert.Equal(6, usage.Tokens.Reasoning);
    }

    [Fact(DisplayName = "上下文跟随最近请求不做累加")]
    public void ContextFollowsTheLatestRequestWithoutBeingSummed()
    {
        ExecutionUsage usage = ExecutionUsage.None
            .BeginRequest()
            .CompleteRequest(new TokenUsage(100, 20, 120, 80, 5))
            .BeginRequest()
            .CompleteRequest(new TokenUsage(50, 10, 60, 10, 1));

        Assert.Equal(150, usage.Tokens.Input);
        Assert.Equal(50, usage.ContextTokens);
    }

    [Fact(DisplayName = "没有用量的请求清空上下文")]
    public void ARequestWithoutUsageClearsTheContext()
    {
        ExecutionUsage usage = ExecutionUsage.None
            .BeginRequest()
            .CompleteRequest(new TokenUsage(100, 20, 120, 80, 5))
            .BeginRequest()
            .CompleteRequest(null);

        Assert.Equal(100, usage.Tokens.Input);
        Assert.Null(usage.ContextTokens);
    }

    [Fact(DisplayName = "没有输入的请求使上下文为空")]
    public void ARequestWithoutInputLeavesTheContextEmpty()
    {
        ExecutionUsage usage = ExecutionUsage.None
            .BeginRequest()
            .CompleteRequest(new TokenUsage(null, 20, 20, null, null));

        Assert.Null(usage.ContextTokens);
    }

    [Fact(DisplayName = "未知用量不按零处理")]
    public void UnknownUsageIsNotTreatedAsZero()
    {
        TokenUsage usage = new TokenUsage(100, null, null, null, null)
            .Add(new TokenUsage(null, 20, null, null, null));

        Assert.Equal(100, usage.Input);
        Assert.Equal(20, usage.Output);
        Assert.Equal(120, usage.Total);
        Assert.Null(usage.CachedInput);
    }

    [Fact(DisplayName = "输入或输出缺失时保留提供方总量")]
    public void ProviderTotalIsKeptWhenInputOrOutputIsMissing()
    {
        TokenUsage usage = new TokenUsage(null, null, 70, null, null)
            .Add(new TokenUsage(null, null, 30, null, null));

        Assert.Equal(100, usage.Total);
    }

    [Fact(DisplayName = "只有子集计数不算用量")]
    public void SubsetCountsAloneAreNotUsage()
    {
        TokenUsage usage = new(null, null, null, 80, 5);

        Assert.False(usage.Known);
    }

    [Fact(DisplayName = "两侧总量都保留")]
    public void TotalsFromBothSidesAreKept()
    {
        TokenUsage usage = new TokenUsage(100, 20, null, null, null)
            .Add(new TokenUsage(null, null, 50, null, null));

        Assert.Equal(100, usage.Input);
        Assert.Equal(20, usage.Output);
        Assert.Equal(170, usage.Total);
    }

    [Fact(DisplayName = "只有子集计数的请求计为缺失")]
    public void ARequestWithOnlySubsetCountsIsCountedAsMissing()
    {
        ExecutionUsage usage = ExecutionUsage.None
            .BeginRequest()
            .CompleteRequest(new TokenUsage(null, null, null, 80, 5));

        Assert.Equal(1, usage.RequestsWithoutUsage);
        Assert.False(usage.Tokens.Known);
    }
}