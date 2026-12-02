using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Flow.Graph.Shared.StaticGraph;
using ErrorOr;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Ports;

using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Host.Ability.Node.Llm;
using Xunit;

namespace Kuroe.Integration.Tests.Hosting;

/// <summary>执行节点到可用模型的解析：静态端口绑定、模型名解析与目录可达性各分支的判定。</summary>
public sealed class ModelResolutionTests
{
    [Fact(DisplayName = "节点未声明静态模型时被拒绝")]
    public void Node_without_static_model_is_rejected()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        ErrorOr<INodeDeclaration> resolved = Resolve(environment, Graph(value: null, declare: false, bind: false), Host());

        Assert.True(resolved.IsError);
        Assert.Equal("节点 干活 没有声明模型输入端口 MODEL_NAME。", resolved.FirstError.Description);
    }

    [Fact(DisplayName = "常量模型解析到已注册模型")]
    public void Constant_model_resolves_a_registered_model()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        ErrorOr<INodeDeclaration> resolved = Resolve(environment, Graph(value: "fake"), Host());

        Assert.False(resolved.IsError, resolved.ErrorsText());
        Assert.Equal("fake", Declaration(resolved).Model.Value);
    }

    [Fact(DisplayName = "未注册的常量模型被拒绝")]
    public void Constant_model_of_an_unregistered_model_is_rejected()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        ErrorOr<INodeDeclaration> resolved = Resolve(environment, Graph(value: "nope"), Host());

        Assert.True(resolved.IsError);
        Assert.Equal("Catalog.ModelNotFound", resolved.FirstError.Code);
    }

    [Fact(DisplayName = "注入模型解析任务开始输入值")]
    public void Injected_model_resolves_the_task_start_value()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        ErrorOr<INodeDeclaration> resolved = Resolve(environment, Graph(value: null), Host(model: "fake"));

        Assert.False(resolved.IsError, resolved.ErrorsText());
        Assert.Equal("fake", Declaration(resolved).Model.Value);
    }

    [Fact(DisplayName = "注入模型缺少任务值时被拒绝")]
    public void Injected_model_without_a_task_value_is_rejected()
    {
        using TestEnvironment environment = TestEnvironment.Create();

        ErrorOr<INodeDeclaration> resolved = Resolve(environment, Graph(value: null), Host());

        Assert.True(resolved.IsError);
        Assert.Equal("节点 干活 的模型输入端口 MODEL_NAME 没有任务启动值，无法确定使用的模型。", resolved.FirstError.Description);
    }

    private static ErrorOr<INodeDeclaration> Resolve(TestEnvironment environment, NodeGraph graph, IPortTexts startTexts)
    {
        ExecutableNode executable = (ExecutableNode)graph[NodePath.Of("干活")];

        return new NodeModelResolver(environment.Catalog)
            .For(executable, new StaticPortValues(graph, startTexts).For(executable, Kuroe.Flow.Graph.Shared.RuntimeGraph.Nodes.InstanceId.Root));
    }

    private static KuroeNodeDeclaration Declaration(ErrorOr<INodeDeclaration> resolved) =>
        Assert.IsType<KuroeNodeDeclaration>(resolved.Value);

    private static PortTexts Host(string? model = null) =>
        new(model is null
            ? []
            : new Dictionary<PortName, string> { [new PortName("MODEL_NAME")] = model });

    private static NodeGraph Graph(string? value, bool declare = true, bool bind = true) => new(
    [new Port(new PortName("MODEL_NAME"), PortTypes.Text, null, value, mode: PortMode.Constant)],
    [
        new ExecutableNode
        {
            Path = NodePath.Of("干活"),
            Type = LlmNodeTypes.Create(new LlmParameters
            {
                Model = new PortName("MODEL_NAME"),
                PromptInputs = [],
            }),
            Spec = new ExecutableSpec(),
            Inputs = declare ? [new InputPort(new PortName("MODEL_NAME"), PortTypes.Text)] : [],
            InputBindings = bind
                ? new Dictionary<PortName, InputBinding>
                {
                    [new PortName("MODEL_NAME")] = InputBinding.Start(
                        NodePath.Of("干活"),
                        new PortName("MODEL_NAME"),
                        new PortName("MODEL_NAME"),
                        PortTypes.Text,
                        Role: BindingRole.Static),
                }
                : null,
            Outputs = [],
            MaxExecutions = ExecutableSpec.DefaultMaxExecutions,
        },
    ], [],
    staticInputs: declare && bind
        ? new Dictionary<NodePath, IReadOnlyDictionary<PortName, StaticResolution>>
        {
            [NodePath.Of("干活")] = new Dictionary<PortName, StaticResolution>
            {
                [new PortName("MODEL_NAME")] = ModelResolution(value),
            },
        }
        : null);

    private static StaticResolution ModelResolution(string? value) =>
        value is { Length: > 0 }
            ? StaticResolution.StartFixed(new PortName("MODEL_NAME"), value)
            : StaticResolution.StartInjected(new PortName("MODEL_NAME"));
}
