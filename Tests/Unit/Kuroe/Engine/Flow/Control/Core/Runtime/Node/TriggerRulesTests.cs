using Kuroe.Flow.Control.Runtime.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Control.Tests.Runtime.Node;

/// <summary>输出触发判定：直接构造端口配置与产出触发值，断言下游是否启动。</summary>
public sealed class TriggerRulesTests
{
    private static readonly PortName Conclusion = new("结论");

    [Fact(DisplayName = "静默端口总是发布")]
    public void SilentPortAlwaysFires()
    {
        Assert.True(TriggerRules.Output(Text(), new PortValue("内容", false)));
    }

    [Fact(DisplayName = "触发端口使用提交值")]
    public void TriggerPortUsesTheSubmittedValue()
    {
        Assert.True(TriggerRules.Output(TriggerText(), new PortValue("内容", true)));
        Assert.False(TriggerRules.Output(TriggerText(), new PortValue("内容", false)));
    }

    [Fact(DisplayName = "触发端口没有值也发布")]
    public void TriggerPortFiresWithoutAValue()
    {
        Assert.True(TriggerRules.Output(TriggerText(), null));
        Assert.True(TriggerRules.Output(TriggerText(), new PortValue("内容")));
    }

    [Fact(DisplayName = "信号端口默认按普通处理")]
    public void SignalPortIsPlainByDefault()
    {
        Assert.True(TriggerRules.Output(new Port(Conclusion, PortTypes.Signal), new PortValue(null, false)));
    }

    [Fact(DisplayName = "触发信号端口使用提交值")]
    public void TriggerSignalPortUsesTheSubmittedValue()
    {
        Port signal = new(Conclusion, PortTypes.Signal, mode: PortMode.Trigger);

        Assert.False(TriggerRules.Output(signal, new PortValue(null, false)));
        Assert.True(TriggerRules.Output(signal, new PortValue(null, true)));
    }

    [Fact(DisplayName = "普通容器输出忽略成员值")]
    public void PlainContainerOutputIgnoresTheMemberValue()
    {
        Assert.True(TriggerRules.Container(Text(), true, false));
    }

    [Fact(DisplayName = "触发容器输出转发成员值")]
    public void TriggeredContainerOutputForwardsTheMemberValue()
    {
        Assert.False(TriggerRules.Container(TriggerText(), true, false));
        Assert.True(TriggerRules.Container(TriggerText(), true, true));
    }

    [Fact(DisplayName = "未释放的容器输出照常发布")]
    public void UnreleasedContainerOutputFires()
    {
        Assert.True(TriggerRules.Container(TriggerText(), false, false));
    }

    private static Port Text() => new(Conclusion, PortTypes.Text);

    private static Port TriggerText() => new(Conclusion, PortTypes.Text, mode: PortMode.Trigger);
}
