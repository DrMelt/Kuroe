using Kuroe.Flow.Control.Runtime.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Control.Tests.Runtime.Node;

/// <summary>任务内开始来源：任务启动即放行，只有动态承载内容的端口给出内容。</summary>
public sealed class RuntimeStartSourceTests
{
    private static readonly PortName Goal = new("目标");
    private static readonly PortName Signal = new("启动");
    private static readonly PortName Model = new("模型");

    [Fact(DisplayName = "来源以单个修订发布")]
    public void SourceIsReleasedWithASingleRevision()
    {
        RuntimeStartSource source = Source();

        Assert.True(source.Released);
        Assert.Equal(1, source.Revision);
        Assert.True(source.Triggers(Signal));
    }

    [Fact(DisplayName = "动态内容端口携带开始文本")]
    public void DynamicContentPortCarriesTheStartText()
    {
        RuntimeStartSource source = Source();

        ContextValue value = Assert.Single(source.OutputValues(Goal));

        Assert.Equal("做", value.Text);
        Assert.Equal(Goal, Assert.IsType<StartSource>(value.Origin).Port);
    }

    [Fact(DisplayName = "信号与常量端口不携带内容")]
    public void SignalAndConstantPortsCarryNoContent()
    {
        RuntimeStartSource source = Source();

        Assert.Empty(source.OutputValues(Signal));
        Assert.Empty(source.OutputValues(Model));
    }

    private static RuntimeStartSource Source() => new(
        [
            new Port(Goal, PortTypes.Text),
            new Port(Signal, PortTypes.Signal),
            new Port(Model, PortTypes.Text, value: "固定", mode: PortMode.Constant),
        ],
        new PortTexts(new Dictionary<PortName, string>
        {
            [Goal] = "做",
            [Signal] = "开始",
            [Model] = "固定",
        }));
}
