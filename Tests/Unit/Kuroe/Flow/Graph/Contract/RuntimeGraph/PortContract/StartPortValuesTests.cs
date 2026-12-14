using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Graph.Contract.Tests.RuntimeGraph.PortContract;

/// <summary>开始端口文本视图：只覆盖承载内容的开始端口，取值按固定值、宿主给值、提交输入排序。</summary>
public sealed class StartPortValuesTests
{
    private static readonly PortName Goal = new("目标");
    private static readonly PortName Signal = new("启动");
    private static readonly PortName Model = new("模型");

    [Fact(DisplayName = "信号开始端口不出现在视图")]
    public void SignalStartPortStaysOutOfTheView()
    {
        StartPortValues values = new(
            [new Port(Goal, PortTypes.Text), new Port(Signal, PortTypes.Signal)],
            PortTexts.Empty,
            new StartInputs([new StartInput(Goal, "做"), new StartInput(Signal, "开始")]));

        Assert.Equal("做", values.Text(Goal));
        Assert.Null(values.Text(Signal));
    }

    [Fact(DisplayName = "固定值优先于宿主与提交文本")]
    public void FixedValueWinsOverHostAndSubmittedText()
    {
        PortName port = new("分支");
        StartPortValues values = new(
            [new Port(port, PortTypes.Text, value: "固定", mode: PortMode.Constant)],
            new PortTexts(new Dictionary<PortName, string> { [port] = "宿主" }),
            StartInputs.Single(port, "提交"));

        Assert.Equal("固定", values.Text(port));
    }

    [Fact(DisplayName = "宿主文本优先于提交文本")]
    public void HostTextWinsOverSubmittedText()
    {
        StartPortValues values = new(
            [new Port(Model, PortTypes.Text)],
            new PortTexts(new Dictionary<PortName, string> { [Model] = "宿主" }),
            StartInputs.Single(Model, "提交"));

        Assert.Equal("宿主", values.Text(Model));
    }

    [Fact(DisplayName = "常量内容端口采用提交文本")]
    public void ConstantContentPortTakesSubmittedText()
    {
        PortName context = new("背景");
        StartPortValues values = new(
            [new Port(context, PortTypes.Context, mode: PortMode.Constant)],
            PortTexts.Empty,
            StartInputs.Single(context, "提交"));

        Assert.Equal("提交", values.Text(context));
    }
}
