using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Flow.Graph.Shared.Tests.RuntimeGraph.Execution;

/// <summary>执行输入的端口文本：按输入取值汇总。</summary>
public sealed class GraphExecutionInputTests
{
    private static readonly PortName Content = new("正文");

    [Fact(DisplayName = "默认执行次数与输入")]
    public void Defaults_execution_count_and_inputs()
    {
        GraphExecutionInput input = Input();

        Assert.Equal(1, input.ExecutionCount);
        Assert.Empty(input.Inputs);
    }

    [Fact(DisplayName = "文本来自输入取值")]
    public void Text_reads_input_values()
    {
        GraphExecutionInput input = Input(Value("内容"));

        Assert.Equal("内容", input.Text(Content));
    }

    [Fact(DisplayName = "同端口多段取值按空行连接")]
    public void Multiple_values_join_with_blank_lines()
    {
        GraphExecutionInput input = Input(Value("一"), Value("二"));

        Assert.Equal("一\n\n二", input.Text(Content));
    }

    [Fact(DisplayName = "未声明端口没有文本")]
    public void Undeclared_port_has_no_text()
    {
        GraphExecutionInput input = Input();

        Assert.Null(input.Text(new PortName("未装配")));
    }

    private static InputValue Value(string text) =>
        new(Content, new ContextValue(new StartSource(Content), text));

    private static GraphExecutionInput Input(params InputValue[] inputs) => new()
    {
        Task = new TaskId(1),
        Node = NodePath.Of("节点"),
        Type = new FakeNodeType(),
        Inputs = inputs,
    };

    private sealed class FakeNodeType : INodeType
    {
        public NodeKind Kind { get; } = new("Fake");

        public NodeTypeShape Shape { get; } = new();
    }
}