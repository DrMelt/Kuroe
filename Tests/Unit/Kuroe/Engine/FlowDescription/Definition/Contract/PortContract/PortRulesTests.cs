using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.PortContract;

/// <summary>端口规则：交回判定按端口语义、模式与产出模式给出，原始名清单按声明序生成。</summary>
public sealed class PortRulesTests
{
    [Fact(DisplayName = "提交规则覆盖文本与信号语义")]
    public void SubmissionCoversTextAndSignalSemantics()
    {
        Assert.True(PortRules.RequiresSubmission(PortTypes.Text));
        Assert.True(PortRules.RequiresSubmission(PortTypes.Signal));
        Assert.False(PortRules.RequiresSubmission(PortTypes.Context));
        Assert.True(PortRules.CarriesText(PortTypes.Text));
        Assert.False(PortRules.CarriesText(PortTypes.Signal));
        Assert.True(PortRules.RequiresValue(PortTypes.Text));
        Assert.True(PortRules.RequiresValue(PortTypes.Context));
        Assert.False(PortRules.RequiresValue(PortTypes.Signal));
    }

    [Fact(DisplayName = "运行期常量端口只对单次节点可提交")]
    public void RuntimeConstantPortsAreSubmittableOnlyForOnceNodes()
    {
        Port constant = new(new PortName("常量"), PortTypes.Text, mode: PortMode.Constant);

        Assert.False(PortRules.RequiresSubmission(constant, NodeEmission.Repeated));
        Assert.True(PortRules.RequiresSubmission(constant, NodeEmission.Once));
        Assert.Empty(PortRules.SubmittablePorts([constant], NodeEmission.Repeated));
        Assert.Single(PortRules.SubmittablePorts([constant], NodeEmission.Once));
    }

    [Fact(DisplayName = "名称清单列出原始端口名")]
    public void NamesListTheOriginalPortNames()
    {
        Assert.Equal(
            "结论、通过、完成",
            PortRules.Names([
                new Port(new PortName("结论"), PortTypes.Text, mode: PortMode.Trigger),
                new Port(new PortName("通过"), PortTypes.Signal, mode: PortMode.Trigger),
                new Port(new PortName("完成"), PortTypes.Signal)
            ]));
    }
}
