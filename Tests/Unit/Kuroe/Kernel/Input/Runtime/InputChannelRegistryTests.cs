using ErrorOr;
using Kuroe.Kernel.Input.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Kernel.Input.Runtime.Tests;

/// <summary>输入通道按任务与步骤保存等待登记，交付调用接收委托并撤销登记。</summary>
public sealed class InputChannelRegistryTests
{
    private static readonly TaskId Task = new(1);
    private static readonly FlowStepPath Step = FlowStepPath.Of("整体", "收话");

    [Fact(DisplayName = "接受使步骤待处理")]
    public void AcceptMakesTheStepPending()
    {
        InputChannelRegistry channel = new();

        channel.Accept(Task, Step, FlowPendingKind.Input, "要做什么", _ => { });

        FlowPendingStep pending = Assert.Single(channel.Pending(Task));
        Assert.Equal(Step, pending.Step);
        Assert.Equal(FlowPendingKind.Input, pending.Kind);
        Assert.Equal("要做什么", pending.Question);
    }

    [Fact(DisplayName = "接受替换同一步骤的注册")]
    public void AcceptReplacesTheRegistrationForTheSameStep()
    {
        InputChannelRegistry channel = new();
        string? received = null;

        channel.Accept(Task, Step, FlowPendingKind.Input, "旧", _ => received = "旧");
        channel.Accept(Task, Step, FlowPendingKind.Approve, "新", _ => received = "新");

        FlowPendingStep pending = Assert.Single(channel.Pending(Task));
        Assert.Equal(FlowPendingKind.Approve, pending.Kind);
        Assert.Equal("新", pending.Question);

        Assert.False(channel.Deliver(Task, Step, string.Empty).IsError);
        Assert.Equal("新", received);
    }

    [Fact(DisplayName = "交付调用接收方并移除步骤")]
    public void DeliverInvokesTheReceiverAndRemovesTheStep()
    {
        InputChannelRegistry channel = new();
        string? received = null;
        channel.Accept(Task, Step, FlowPendingKind.Input, null, text => received = text);

        Assert.False(channel.Deliver(Task, Step, "回答").IsError);

        Assert.Equal("回答", received);
        Assert.Empty(channel.Pending(Task));
    }

    [Fact(DisplayName = "交付未知步骤返回错误")]
    public void DeliverUnknownStepReturnsAnError()
    {
        InputChannelRegistry channel = new();

        Error error = channel.Deliver(Task, Step, "回答").FirstError;

        Assert.Equal(InputErrors.NotAwaiting, error.Code);
    }

    [Fact(DisplayName = "拒绝移除步骤")]
    public void DeclineRemovesTheStep()
    {
        InputChannelRegistry channel = new();
        channel.Accept(Task, Step, FlowPendingKind.Input, null, _ => { });

        channel.Decline(Task, Step);

        Assert.Empty(channel.Pending(Task));
    }

    [Fact(DisplayName = "移除清除任务的全部步骤")]
    public void RemoveClearsAllStepsOfTheTask()
    {
        InputChannelRegistry channel = new();
        channel.Accept(Task, Step, FlowPendingKind.Input, null, _ => { });
        channel.Accept(Task, FlowStepPath.Of("整体", "审阅"), FlowPendingKind.Approve, null, _ => { });

        channel.Remove(Task);

        Assert.Empty(channel.Pending(Task));
    }

    [Fact(DisplayName = "各任务相互隔离")]
    public void TasksAreIsolated()
    {
        InputChannelRegistry channel = new();
        TaskId other = new(2);
        channel.Accept(Task, Step, FlowPendingKind.Input, null, _ => { });

        Assert.Empty(channel.Pending(other));
        channel.Deliver(other, Step, "回答").AssertErrorCode(InputErrors.NotAwaiting);
    }
}