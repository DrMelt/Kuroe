using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Output;
using Xunit;

namespace Kuroe.Kernel.Execution.Shared.Tests;

/// <summary>执行输出状态：输出缓存与无法完成上报同为一身，供记录与恢复共用。</summary>
public sealed class ExecutionOutputStateTests
{
    [Fact(DisplayName = "空输出状态没有产出也没有上报")]
    public void Empty_state_has_no_outputs_and_no_report()
    {
        Assert.Empty(ExecutionOutputState.Empty.Outputs.Produced);
        Assert.Null(ExecutionOutputState.Empty.CannotComplete);
    }

    [Fact(DisplayName = "输出状态可以只带上报")]
    public void A_state_can_carry_only_a_report()
    {
        ExecutionOutputState state = new(ExecutionOutputCache.Empty, new CannotCompleteReport("缺少资料"));

        Assert.Equal("缺少资料", state.CannotComplete?.Reason);
        Assert.Empty(state.Outputs.Produced);
    }
}