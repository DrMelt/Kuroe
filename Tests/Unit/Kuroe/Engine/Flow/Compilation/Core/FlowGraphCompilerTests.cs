using ErrorOr;
using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.Host.Ability.Node.Container;
using Kuroe.FlowDescription.Compilation.Library;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Semantics;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Compilation.Tests;

/// <summary>图编译从展开描述建立执行视图。</summary>
public sealed class FlowGraphCompilerTests
{
    [Fact(DisplayName = "单执行节点的流程可以建立图视图")]
    public void ASingleExecutableFlowBuildsAGraph()
    {
        NodeSpec root = new()
        {
            Label = new NodeLabel("整体"),
            Type = ContainerNodeTypes.Type,
            Inputs = [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text)],
            Bindings = new Dictionary<PortName, PortRef> { [new PortName("MODEL_NAME")] = PortRef.Start(new PortName("MODEL_NAME")) },
            Nodes =
            [
                new NodeSpec
                {
                    Label = new NodeLabel("干活"),
                    Type = LlmNodeTypes.Create(new LlmParameters
                    {
                        Model = new PortName("MODEL_NAME"),
                        PromptInputs = [],
                    }),
                    Inputs = [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text)],
                    Bindings = new Dictionary<PortName, PortRef> { [new PortName("MODEL_NAME")] = PortRef.Bound(new PortName("MODEL_NAME")) },
                    Spec = new ExecutableSpec(),
                },
            ],
        };
        FlowDefinition flow = new(
            new FlowName("测试"),
            null,
            [new Port(new PortName("MODEL_NAME"), PortTypes.Text, mode: PortMode.Constant)],
            root);

        ErrorOr<IReadOnlyList<FlowDefinition>> expanded = new NodeLibraryExpander().Expand([flow], []);
        Assert.False(expanded.IsError, string.Join("；", expanded.ErrorsOrEmptyList.Select(error => error.Description)));

        ErrorOr<FlowGraph> compiled = new FlowGraphCompiler(new FlowSemanticsAnalyzer()).Compile(expanded.Value[0]);

        Assert.False(compiled.IsError, string.Join("；", compiled.ErrorsOrEmptyList.Select(error => error.Description)));
        Assert.Single(compiled.Value.Graph.ExecutableNodes);
    }
}
