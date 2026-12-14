using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Graph.Contract.Tests.RuntimeGraph.Node;

/// <summary>一次发布：版本、触发位与内容同属一份产出，读取按端口进行。</summary>
public sealed class PublicationTests
{
    [Fact(DisplayName = "没有触发条目的端口照常发布并保留记录的 false")]
    public void PortsWithoutATriggerEntryFireAndRecordedFalseIsKept()
    {
        Publication publication = new(
            1,
            new Dictionary<PortName, bool> { [new PortName("停")] = false },
            new Dictionary<PortName, IReadOnlyList<ContextValue>>());

        Assert.False(publication.Fires(new PortName("停")));
        Assert.True(publication.Fires(new PortName("走")));
    }

    [Fact(DisplayName = "内容按端口读取缺失端口为空")]
    public void ContentIsReadPerPortAndMissingPortsAreEmpty()
    {
        PortName port = new("结论");
        Publication publication = new(
            1,
            new Dictionary<PortName, bool>(),
            new Dictionary<PortName, IReadOnlyList<ContextValue>>
            {
                [port] = [new ContextValue(new StartSource(port), "内容")],
            });

        Assert.Equal("内容", Assert.Single(publication.Output(port)).Text);
        Assert.Empty(publication.Output(new PortName("另一端口")));
        Assert.Equal("内容", publication.Text(port));
        Assert.Null(publication.Text(new PortName("另一端口")));
    }

    [Fact(DisplayName = "文本按来源顺序连接多个值")]
    public void TextJoinsMultipleValuesInSourceOrder()
    {
        PortName port = new("上下文");
        Publication publication = new(
            1,
            new Dictionary<PortName, bool>(),
            new Dictionary<PortName, IReadOnlyList<ContextValue>>
            {
                [port] =
                [
                    new ContextValue(new StartSource(port), "一"),
                    new ContextValue(new StartSource(port), "二"),
                ],
            });

        Assert.Equal("一\n\n二", publication.Text(port));
    }
}
