using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Graph.Contract.Tests.RuntimeGraph.Node;

/// <summary>一次激活的输入：按输入端口给出取值与文本。</summary>
public sealed class NodeInputValuesTests
{
    private static readonly PortName Content = new("正文");
    private static readonly PortName Approval = new("批准");

    [Fact(DisplayName = "文本按绑定顺序连接值")]
    public void TextJoinsValuesInBindingOrder()
    {
        NodeInputValues values = new(
            [
                new NodeInputValue(Content, PortTypes.Text, Value("一")),
                new NodeInputValue(Content, PortTypes.Text, Value("二")),
            ],
            new HashSet<PortName> { Content });

        Assert.Equal("一\n\n二", values.Text(Content));
        Assert.Equal(2, values.Values(Content).Count);
    }

    [Fact(DisplayName = "端口没有值时文本为空")]
    public void TextIsEmptyWhenThePortHasNoValue()
    {
        NodeInputValues values = new([], new HashSet<PortName>());

        Assert.Null(values.Text(Content));
        Assert.Empty(values.Values(Content));
        Assert.False(values.Connected(Content));
    }

    [Fact(DisplayName = "连接判定区分没有值的端口")]
    public void ConnectedDistinguishesPortsWithoutValues()
    {
        NodeInputValues values = new([], new HashSet<PortName> { Approval });

        Assert.True(values.Connected(Approval));
        Assert.False(values.Connected(Content));
    }

    [Fact(DisplayName = "静态文本经文本读取且不进入动态值")]
    public void StaticTextsAreReadThroughTextAndStayOutOfDynamicValues()
    {
        PortName staticPort = new("静态");
        NodeInputValues values = new([], new HashSet<PortName>());

        NodeInputValues withStatic = values.WithStatic(
            new PortTexts(new Dictionary<PortName, string> { [staticPort] = "静态值" }));

        Assert.Equal("静态值", withStatic.Text(staticPort));
        Assert.Null(withStatic.Text(new PortName("动态")));
        Assert.Empty(withStatic.Values(staticPort));
    }

    [Fact(DisplayName = "空静态文本保留实例")]
    public void EmptyStaticTextsKeepTheInstance()
    {
        NodeInputValues values = new([], new HashSet<PortName>());

        Assert.Same(values, values.WithStatic(PortTexts.Empty));
    }

    [Fact(DisplayName = "文本经同一条目读取静态端口")]
    public void TextReadsAStaticPortThroughTheSameEntry()
    {
        PortName port = new("路径");

        NodeInputValues values = new(
            [new NodeInputValue(port, PortTypes.Text, Value("动态值"))],
            new HashSet<PortName> { port },
            staticTexts: new PortTexts(new Dictionary<PortName, string> { [port] = "静态值" }));

        Assert.Equal("静态值", values.Text(port));
    }

    private static ContextValue Value(string text) => new(new StartSource(Content), text);
}