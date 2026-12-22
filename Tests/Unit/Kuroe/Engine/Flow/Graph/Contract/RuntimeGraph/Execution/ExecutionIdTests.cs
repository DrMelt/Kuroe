using Xunit;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Flow.Graph.Contract.Tests.RuntimeGraph.Execution;

/// <summary>执行号的展示文本。</summary>
public sealed class ExecutionIdTests
{
    [Fact(DisplayName = "执行号渲染为可读文本")]
    public void IdRendersForTheHumanReader() =>
        Assert.Equal("执行 #7", new ExecutionId(7).ToString());
}
