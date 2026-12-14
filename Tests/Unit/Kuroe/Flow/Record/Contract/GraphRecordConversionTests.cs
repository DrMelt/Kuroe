using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Flow.Record.Contract.Tests;

/// <summary>图记录的步骤标识与来源标识往返。</summary>
public sealed class GraphRecordConversionTests
{
    [Fact(DisplayName = "目标往返节点路径")]
    public void TargetRoundTripsNodePath()
    {
        NodePath path = NodePath.Of("整体", "计划/复核");

        NodePath parsed = GraphRecordSteps.Parse(GraphRecordSteps.Format(path));

        Assert.Equal(path, parsed);
    }

    [Fact(DisplayName = "执行来源往返")]
    public void ExecutionSourceRoundTrips()
    {
        ContextSource source = new ExecutionSource(new ExecutionId(3), NodePath.Of("整体", "计划"), new PortName("结论"));

        ContextSource parsed = GraphRecordSources.Read(GraphRecordSources.Write(source));

        Assert.Equal(source, parsed);
    }

    [Fact(DisplayName = "开始来源往返")]
    public void StartSourceRoundTrips()
    {
        ContextSource source = new StartSource(new PortName("目标"));

        ContextSource parsed = GraphRecordSources.Read(GraphRecordSources.Write(source));

        Assert.Equal(source, parsed);
    }

    [Fact(DisplayName = "非法来源被拒绝")]
    public void InvalidSourceIsRejected()
    {
        Assert.Throws<FormatException>(() => GraphRecordSources.Read("unknown:1:2:3"));
        Assert.Throws<FormatException>(() => GraphRecordSources.Read("start"));
    }
}