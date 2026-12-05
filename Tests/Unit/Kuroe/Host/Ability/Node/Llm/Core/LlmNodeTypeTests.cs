using Kuroe.FlowDescription.Description.Shared.Reporting;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Host.Ability.Node.Llm.Tests;

/// <summary>Llm 节点类型：类型名与注册、静态形状与类型规则。</summary>
public sealed class LlmNodeTypeTests
{
    private static readonly PortName ModelPort = new("MODEL_NAME");
    private static readonly PortName Goal = new("目标");

    [Fact(DisplayName = "LLM 节点名称是文件书写的种类")]
    public void Name_is_the_kind_written_in_files()
    {
        LlmNodeType type = new(null);

        Assert.Equal("Llm", LlmNodeTypes.Name.Value);
        Assert.Equal(LlmNodeTypes.Name, type.Kind);
    }

    [Fact(DisplayName = "LLM 类型创建把声明保留在实例上")]
    public void Create_keeps_the_declaration_on_the_instance()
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
    public void Shape_dispatches_executions_without_contract_inputs()
    {
        NodeTypeShape shape = LlmNodeTypes.Shape;

        Assert.True(shape.DispatchesExecutions);
        Assert.False(shape.Organizes);
        Assert.Empty(shape.ContractInputs);
        Assert.Equal([PortTypes.Text, PortTypes.Context, PortTypes.Signal], shape.InputTypes);
        Assert.Equal([PortTypes.Text, PortTypes.Context, PortTypes.Signal], shape.OutputTypes);
    }

    [Fact(DisplayName = "Context 输出由执行器产出，其余端口由契约交回")]
    public void Context_output_is_produced_by_the_executor()
    {
        LlmNodeType type = new(null);

        Assert.Equal(NodeOutputOrigin.Executor, type.OutputOrigin(new Port(new PortName("上下文"), PortTypes.Context)));
        Assert.Equal(NodeOutputOrigin.Contract, type.OutputOrigin(new Port(new PortName("结论"), PortTypes.Text)));
        Assert.Equal(NodeOutputOrigin.Contract, type.OutputOrigin(new Port(new PortName("完成"), PortTypes.Signal)));
    }
    [Fact(DisplayName = "执行上限小于一被拒绝")]
    public void Max_executions_below_one_is_rejected()
    {
        List<string> errors = [];
        LlmNodeType type = Type();

        type.Validate(
            Node(type, new ExecutableSpec { MaxExecutions = 0 }),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Equal(["流程 测试 的节点 干活：MaxExecutions 必须是正整数。"], errors);
    }

    [Fact(DisplayName = "未设置模型被拒绝")]
    public void Missing_model_is_rejected()
    {
        List<string> errors = [];
        LlmNodeType type = new(new LlmParameters { PromptInputs = [] });

        type.Validate(
            Node(type, new ExecutableSpec()),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：Llm 节点必须设置 Model 指定模型输入端口。", errors);
    }

    [Fact(DisplayName = "模型端口必须声明")]
    public void Model_port_must_be_declared()
    {
        List<string> errors = [];
        LlmNodeType type = Type();

        type.Validate(
            Node(type, new ExecutableSpec(), inputs: [new InputPort(Goal, PortTypes.Text)]),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：Llm 节点必须声明模型输入端口 MODEL_NAME。", errors);
    }

    [Fact(DisplayName = "模型端口必须是文本")]
    public void Model_port_must_be_text()
    {
        List<string> errors = [];
        LlmNodeType type = Type();

        type.Validate(
            Node(type, new ExecutableSpec(), inputs: [new InputPort(ModelPort, PortTypes.Signal)]),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：Llm 节点的模型输入 MODEL_NAME 类型只能是 Text。", errors);
    }

    [Fact(DisplayName = "模型端口不能是可选输入")]
    public void Model_port_cannot_be_optional()
    {
        List<string> errors = [];
        LlmNodeType type = Type();

        type.Validate(
            Node(type, new ExecutableSpec(), inputs: [new InputPort(ModelPort, PortTypes.Text, optional: true)]),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：Llm 节点的模型输入 MODEL_NAME 不能是可选输入。", errors);
    }

    [Fact(DisplayName = "模型端口不能只依赖默认值")]
    public void Model_port_cannot_rely_on_a_default()
    {
        List<string> errors = [];
        LlmNodeType type = Type();

        type.Validate(
            Node(
                type,
                new ExecutableSpec(),
                inputs: [new InputPort(ModelPort, PortTypes.Text, defaultValue: "fake")],
                binding: false),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：Llm 节点的模型输入 MODEL_NAME 不能只依赖默认值。", errors);
    }

    [Fact(DisplayName = "模型端口不能来自上游")]
    public void Model_port_cannot_come_from_upstream()
    {
        List<string> errors = [];
        LlmNodeType type = Type();
        NodeSpec node = Node(type, new ExecutableSpec(), binding: false) with
        {
            From = [new FromGroup([new FromLink(ModelPort, PortRef.Start(ModelPort))])],
        };

        type.Validate(node, NodeScope.Flow("测试"), error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：Llm 节点的模型输入 MODEL_NAME 只能经 Bindings 提供。", errors);
    }

    [Fact(DisplayName = "上下文输入端口不能重复")]
    public void Prompt_input_ports_cannot_repeat()
    {
        List<string> errors = [];
        LlmNodeType type = Type(promptInputs: [Goal, Goal]);

        type.Validate(
            Node(type, new ExecutableSpec(), inputs:
            [
                new InputPort(ModelPort, PortTypes.Text),
                new InputPort(Goal, PortTypes.Text),
            ]),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：PromptInputs 的端口 目标 重复。", errors);
    }

    [Fact(DisplayName = "PromptInputs 的端口必须已声明")]
    public void Prompt_input_ports_must_be_declared()
    {
        List<string> errors = [];
        PortName report = new("检查报告");
        LlmNodeType type = Type(promptInputs: [report]);

        type.Validate(
            Node(type, new ExecutableSpec()),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：PromptInputs 的端口 检查报告 没有在 Inputs 中声明。", errors);
    }

    [Fact(DisplayName = "PromptInputs 的端口必须是文本")]
    public void Prompt_input_ports_must_be_text()
    {
        List<string> errors = [];
        LlmNodeType type = Type(promptInputs: [Goal]);

        type.Validate(
            Node(type, new ExecutableSpec(), inputs:
            [
                new InputPort(ModelPort, PortTypes.Text),
                new InputPort(Goal, PortTypes.Signal),
            ]),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：PromptInputs 的端口 目标 类型只能是 Text。", errors);
    }

    [Fact(DisplayName = "PromptInputs 的端口名不能为空")]
    public void Prompt_input_port_names_cannot_be_blank()
    {
        List<string> errors = [];
        LlmNodeType type = Type(promptInputs: [new PortName(" ")]);

        type.Validate(
            Node(type, new ExecutableSpec()),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Equal(["流程 测试 的节点 干活：PromptInputs 的端口名不能为空。"], errors);
    }



    [Fact(DisplayName = "声明的文本 PromptInputs 端口被接受")]
    public void Declared_text_prompt_inputs_are_accepted()
    {
        List<string> errors = [];
        LlmNodeType type = Type(promptInputs: [Goal]);

        type.Validate(
            Node(type, new ExecutableSpec(), inputs:
            [
                new InputPort(ModelPort, PortTypes.Text),
                new InputPort(Goal, PortTypes.Text),
            ]),
            NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Empty(errors);
    }

    [Fact(DisplayName = "显式绑定的 Context 输入与输出被接受")]
    public void Bound_context_ports_are_accepted()
    {
        List<string> errors = [];
        PortName contextInput = new("上轮");
        PortName contextOutput = new("上下文");
        LlmNodeType type = new(new LlmParameters
        {
            Model = ModelPort,
            PromptInputs = [],
            ContextInputs = [contextInput],
            ContextOutput = contextOutput,
        });

        type.Validate(ContextNode(type, contextInput, contextOutput, bindContext: true), NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Empty(errors);
    }

    [Fact(DisplayName = "Context 输入没有绑定被拒绝")]
    public void Unbound_context_input_is_rejected()
    {
        List<string> errors = [];
        PortName contextInput = new("上轮");
        PortName contextOutput = new("上下文");
        LlmNodeType type = new(new LlmParameters
        {
            Model = ModelPort,
            PromptInputs = [],
            ContextInputs = [contextInput],
            ContextOutput = contextOutput,
        });

        type.Validate(ContextNode(type, contextInput, contextOutput, bindContext: false), NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：ContextInputs 的端口 上轮 必须经 Bindings 或 From 绑定。", errors);
    }

    [Fact(DisplayName = "声明 Context 输出时必须配置 ContextOutput")]
    public void Context_output_requires_a_configured_port()
    {
        List<string> errors = [];
        PortName contextInput = new("上轮");
        PortName contextOutput = new("上下文");
        LlmNodeType type = new(new LlmParameters
        {
            Model = ModelPort,
            PromptInputs = [],
            ContextInputs = [contextInput],
        });

        type.Validate(ContextNode(type, contextInput, contextOutput, bindContext: true), NodeScope.Flow("测试"),
            error => errors.Add(error.Description));

        Assert.Contains("流程 测试 的节点 干活：声明了 Context 输出时必须设置 ContextOutput 指定承载端口。", errors);
    }

    private static NodeSpec ContextNode(
        INodeType type,
        PortName contextInput,
        PortName contextOutput,
        bool bindContext) => new()
        {
            Label = new NodeLabel("干活"),
            Type = type,
            Inputs =
            [
                new InputPort(ModelPort, PortTypes.Text),
                new InputPort(contextInput, PortTypes.Context),
            ],
            Bindings = bindContext
                ? new Dictionary<PortName, PortRef>
                {
                    [ModelPort] = PortRef.Start(ModelPort),
                    [contextInput] = PortRef.Start(contextInput),
                }
                : new Dictionary<PortName, PortRef> { [ModelPort] = PortRef.Start(ModelPort) },
            Outputs = [new Port(contextOutput, PortTypes.Context)],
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
            Label = new NodeLabel("干活"),
            Type = type,
            Inputs = inputs ?? [new InputPort(ModelPort, PortTypes.Text)],
            Bindings = binding
            ? new Dictionary<PortName, PortRef> { [ModelPort] = PortRef.Start(ModelPort) }
            : null,
            Outputs = [new Port(new PortName("结论"), PortTypes.Text)],
            Spec = spec,
        };
}
