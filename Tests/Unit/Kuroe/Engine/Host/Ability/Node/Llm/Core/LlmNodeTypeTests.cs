using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Node.Llm.Tests;

/// <summary>Llm 节点类型：类型名与注册、静态形状与类型规则。</summary>
public sealed class LlmNodeTypeTests
{
    private const string FlowName = "测试";
    private const string NodeLabel = "干活";

    private static readonly PortName ModelPort = new("MODEL_NAME");
    private static readonly PortName Goal = new("目标");

    [Fact(DisplayName = "LLM 节点名称是文件书写的种类")]
    public void NameIsTheKindWrittenInFiles()
    {
        LlmNodeType type = new(null);

        Assert.Equal("Llm", LlmNodeTypes.Name.Value);
        Assert.Equal(LlmNodeTypes.Name, type.Kind);
    }

    [Fact(DisplayName = "LLM 类型创建把声明保留在实例上")]
    public void CreateKeepsTheDeclarationOnTheInstance()
    {
        INodeType type = LlmNodeTypes.Create(new LlmParameters
        {
            Model = ModelPort,
            PromptInputs = [Goal],
            Prompt = "拆一下",
        });

        Assert.Equal(LlmNodeTypes.Name, type.Kind);
        LlmParameters parameters = Assert.IsType<LlmParameters>(Assert.IsType<LlmNodeType>(type).Parameters);
        Assert.Equal("拆一下", parameters.Prompt);
        Assert.Equal(ModelPort, parameters.Model);
        Assert.Equal([Goal], parameters.PromptInputs);
    }

    [Fact(DisplayName = "形状派发执行且不声明契约输入")]
    public void ShapeDispatchesExecutionsWithoutContractInputs()
    {
        NodeTypeShape shape = LlmNodeTypes.Shape;

        Assert.True(shape.DispatchesExecutions);
        Assert.False(shape.Organizes);
        Assert.Empty(shape.ContractInputs);
        Assert.Equal([PortTypes.Text, PortTypes.Context, PortTypes.Signal], shape.InputTypes);
        Assert.Equal([PortTypes.Text, PortTypes.Context, PortTypes.Signal], shape.OutputTypes);
    }

    [Fact(DisplayName = "Context 输出由执行器产出，其余端口由契约交回")]
    public void ContextOutputIsProducedByTheExecutor()
    {
        LlmNodeType type = new(null);

        Assert.Equal(NodeOutputOrigin.Executor, type.OutputOrigin(new Port(new PortName("上下文"), PortTypes.Context)));
        Assert.Equal(NodeOutputOrigin.Contract, type.OutputOrigin(new Port(new PortName("结论"), PortTypes.Text)));
        Assert.Equal(NodeOutputOrigin.Contract, type.OutputOrigin(new Port(new PortName("完成"), PortTypes.Signal)));
    }

    [Fact(DisplayName = "执行上限小于一被拒绝")]
    public void MaxExecutionsBelowOneIsRejected()
    {
        LlmNodeType type = Type();

        AssertErrors(
            Failures(type, Node(type, new ExecutableSpec { MaxExecutions = 0 })),
            ExpectedError.Node(FlowName, NodeLabel, "MaxExecutions 必须是正整数。"));
    }

    [Fact(DisplayName = "未设置模型被拒绝")]
    public void MissingModelIsRejected()
    {
        LlmNodeType type = new(new LlmParameters { PromptInputs = [] });

        AssertErrorsContain(
            Failures(type, Node(type, new ExecutableSpec())),
            ExpectedError.Node(FlowName, NodeLabel, "Llm 节点必须设置 Model 指定模型输入端口。"));
    }

    [Fact(DisplayName = "模型端口必须声明")]
    public void ModelPortMustBeDeclared()
    {
        LlmNodeType type = Type();

        AssertErrorsContain(
            Failures(type, Node(type, new ExecutableSpec(), inputs: [new InputPort(Goal, PortTypes.Text)])),
            ExpectedError.Node(FlowName, NodeLabel, "Llm 节点必须声明模型输入端口 MODEL_NAME。"));
    }

    [Fact(DisplayName = "模型端口必须是文本")]
    public void ModelPortMustBeText()
    {
        LlmNodeType type = Type();

        AssertErrorsContain(
            Failures(type, Node(type, new ExecutableSpec(), inputs: [new InputPort(ModelPort, PortTypes.Signal)])),
            ExpectedError.Node(FlowName, NodeLabel, "Llm 节点的模型输入 MODEL_NAME 类型只能是 Text。"));
    }

    [Fact(DisplayName = "模型端口不能是可选输入")]
    public void ModelPortCannotBeOptional()
    {
        LlmNodeType type = Type();

        AssertErrorsContain(
            Failures(
                type,
                Node(type, new ExecutableSpec(), inputs: [new InputPort(ModelPort, PortTypes.Text, optional: true)])),
            ExpectedError.Node(FlowName, NodeLabel, "Llm 节点的模型输入 MODEL_NAME 不能是可选输入。"));
    }

    [Fact(DisplayName = "模型端口不能只依赖默认值")]
    public void ModelPortCannotRelyOnADefault()
    {
        LlmNodeType type = Type();

        AssertErrorsContain(
            Failures(
                type,
                Node(
                    type,
                    new ExecutableSpec(),
                    inputs: [new InputPort(ModelPort, PortTypes.Text, defaultValue: "fake")],
                    binding: false)),
            ExpectedError.Node(FlowName, NodeLabel, "Llm 节点的模型输入 MODEL_NAME 不能只依赖默认值。"));
    }

    [Fact(DisplayName = "模型端口不能来自上游")]
    public void ModelPortCannotComeFromUpstream()
    {
        LlmNodeType type = Type();
        NodeSpec node = Node(type, new ExecutableSpec(), binding: false) with
        {
            From = [new FromGroup([new FromLink(ModelPort, PortRef.Start(ModelPort))])],
        };

        AssertErrorsContain(
            Failures(type, node),
            ExpectedError.Node(FlowName, NodeLabel, "Llm 节点的模型输入 MODEL_NAME 只能经 Bindings 提供。"));
    }

    [Fact(DisplayName = "上下文输入端口不能重复")]
    public void PromptInputPortsCannotRepeat()
    {
        LlmNodeType type = Type(promptInputs: [Goal, Goal]);

        AssertErrorsContain(
            Failures(
                type,
                Node(
                    type,
                    new ExecutableSpec(),
                    inputs:
                    [
                        new InputPort(ModelPort, PortTypes.Text),
                        new InputPort(Goal, PortTypes.Text),
                    ])),
            ExpectedError.Node(FlowName, NodeLabel, "PromptInputs 的端口 目标 重复。"));
    }

    [Fact(DisplayName = "PromptInputs 的端口必须已声明")]
    public void PromptInputPortsMustBeDeclared()
    {
        PortName report = new("检查报告");
        LlmNodeType type = Type(promptInputs: [report]);

        AssertErrorsContain(
            Failures(type, Node(type, new ExecutableSpec())),
            ExpectedError.Node(FlowName, NodeLabel, "PromptInputs 的端口 检查报告 没有在 Inputs 中声明。"));
    }

    [Fact(DisplayName = "PromptInputs 的端口必须是文本")]
    public void PromptInputPortsMustBeText()
    {
        LlmNodeType type = Type(promptInputs: [Goal]);

        AssertErrorsContain(
            Failures(
                type,
                Node(
                    type,
                    new ExecutableSpec(),
                    inputs:
                    [
                        new InputPort(ModelPort, PortTypes.Text),
                        new InputPort(Goal, PortTypes.Signal),
                    ])),
            ExpectedError.Node(FlowName, NodeLabel, "PromptInputs 的端口 目标 类型只能是 Text。"));
    }

    [Fact(DisplayName = "PromptInputs 的端口名不能为空")]
    public void PromptInputPortNamesCannotBeBlank()
    {
        LlmNodeType type = Type(promptInputs: [new PortName(" ")]);

        AssertErrors(
            Failures(type, Node(type, new ExecutableSpec())),
            ExpectedError.Node(FlowName, NodeLabel, "PromptInputs 的端口名不能为空。"));
    }

    [Fact(DisplayName = "文本语义的自定义端口可用于模型与普通输入")]
    public void CustomTextSemanticPortsAreAccepted()
    {
        PortType custom = PortType.Create("Audit", PortSemantics.Text, PortMode.Plain, PortMode.Plain);
        LlmNodeType type = Type(promptInputs: [Goal]);

        Assert.Empty(Failures(
            type,
            Node(
                type,
                new ExecutableSpec(),
                inputs:
                [
                    new InputPort(ModelPort, custom),
                    new InputPort(Goal, custom),
                ])));
    }

    [Fact(DisplayName = "上下文语义的自定义端口可用于 Context 输入与输出")]
    public void CustomContextSemanticPortsAreAccepted()
    {
        PortName contextInput = new("上轮");
        PortName contextOutput = new("上下文");
        PortType custom = PortType.Create("Trace", PortSemantics.Context, PortMode.Plain, PortMode.Plain);
        LlmNodeType type = new(new LlmParameters
        {
            Model = ModelPort,
            PromptInputs = [],
            ContextInputs = [contextInput],
            ContextOutput = contextOutput,
        });

        Assert.Empty(Failures(type, ContextNode(type, contextInput, contextOutput, bindContext: true, contextPort: custom)));
    }

    [Fact(DisplayName = "声明的文本 PromptInputs 端口被接受")]
    public void DeclaredTextPromptInputsAreAccepted()
    {
        LlmNodeType type = Type(promptInputs: [Goal]);

        Assert.Empty(Failures(
            type,
            Node(
                type,
                new ExecutableSpec(),
                inputs:
                [
                    new InputPort(ModelPort, PortTypes.Text),
                    new InputPort(Goal, PortTypes.Text),
                ])));
    }

    [Fact(DisplayName = "显式绑定的 Context 输入与输出被接受")]
    public void BoundContextPortsAreAccepted()
    {
        PortName contextInput = new("上轮");
        PortName contextOutput = new("上下文");
        LlmNodeType type = new(new LlmParameters
        {
            Model = ModelPort,
            PromptInputs = [],
            ContextInputs = [contextInput],
            ContextOutput = contextOutput,
        });

        Assert.Empty(Failures(type, ContextNode(type, contextInput, contextOutput, bindContext: true)));
    }

    [Fact(DisplayName = "Context 输入没有绑定被拒绝")]
    public void UnboundContextInputIsRejected()
    {
        PortName contextInput = new("上轮");
        PortName contextOutput = new("上下文");
        LlmNodeType type = new(new LlmParameters
        {
            Model = ModelPort,
            PromptInputs = [],
            ContextInputs = [contextInput],
            ContextOutput = contextOutput,
        });

        AssertErrorsContain(
            Failures(type, ContextNode(type, contextInput, contextOutput, bindContext: false)),
            ExpectedError.Node(FlowName, NodeLabel, "ContextInputs 的端口 上轮 必须经 Bindings 或 From 绑定。"));
    }

    [Fact(DisplayName = "声明 Context 输出时必须配置 ContextOutput")]
    public void ContextOutputRequiresAConfiguredPort()
    {
        PortName contextInput = new("上轮");
        PortName contextOutput = new("上下文");
        LlmNodeType type = new(new LlmParameters
        {
            Model = ModelPort,
            PromptInputs = [],
            ContextInputs = [contextInput],
        });

        AssertErrorsContain(
            Failures(type, ContextNode(type, contextInput, contextOutput, bindContext: true)),
            ExpectedError.Node(FlowName, NodeLabel, "声明了 Context 输出时必须设置 ContextOutput 指定承载端口。"));
    }

    private static IReadOnlyList<Error> Failures(LlmNodeType type, NodeSpec node)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, NodeLabel);
        type.Validate(node, errors.Scope, errors.Add);

        return errors.Errors;
    }

    private static NodeSpec ContextNode(
        INodeType type,
        PortName contextInput,
        PortName contextOutput,
        bool bindContext,
        PortType? contextPort = null) => new()
        {
            Label = new NodeLabel(NodeLabel),
            Type = type,
            Inputs =
            [
                new InputPort(ModelPort, PortTypes.Text),
                new InputPort(contextInput, contextPort ?? PortTypes.Context),
            ],
            Bindings = bindContext
                ? new Dictionary<PortName, PortRef>
                {
                    [ModelPort] = PortRef.Start(ModelPort),
                    [contextInput] = PortRef.Start(contextInput),
                }
                : new Dictionary<PortName, PortRef> { [ModelPort] = PortRef.Start(ModelPort) },
            Outputs = [new Port(contextOutput, contextPort ?? PortTypes.Context)],
            Spec = new ExecutableSpec(),
        };

    private static LlmNodeType Type(
        PortName? model = null,
        IReadOnlyList<PortName>? promptInputs = null) => new(new LlmParameters
        {
            Model = model ?? ModelPort,
            PromptInputs = promptInputs ?? [],
        });

    private static NodeSpec Node(
        INodeType type,
        ExecutableSpec spec,
        IReadOnlyList<InputPort>? inputs = null,
        bool binding = true) => new()
        {
            Label = new NodeLabel(NodeLabel),
            Type = type,
            Inputs = inputs ?? [new InputPort(ModelPort, PortTypes.Text)],
            Bindings = binding
                ? new Dictionary<PortName, PortRef> { [ModelPort] = PortRef.Start(ModelPort) }
                : null,
            Outputs = [new Port(new PortName("结论"), PortTypes.Text)],
            Spec = spec,
        };
}
