using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Description.Contract.Reporting;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.Llm;

/// <summary>Llm 类型：由模型执行并交回端口产出。运行期对象由引擎按形状建立，类型专属声明封在实例里。</summary>
public sealed class LlmNodeType(
    LlmParameters? parameters,
    IToolContractCatalog? contracts = null)
    : INodeType, INodeTypeValidation, IExecutorIdentitySource
{
    /// <summary>本节点的类型专属声明，未声明时为空。</summary>
    public LlmParameters? Parameters { get; } = parameters;

    /// <summary>装载期可用的工具契约，未经过工具装配时为空。</summary>
    private IToolContractCatalog? Contracts { get; } = contracts;

    /// <summary>类型名。</summary>
    public NodeKind Kind => LlmNodeTypes.Name;

    /// <summary>本类型的执行器身份，与本类型执行器绑定给出的身份一致。</summary>
    public ExecutorIdentity Executor => LlmExecutionReports.Executor;

    /// <summary>Llm 类型的静态形状。</summary>
    public NodeTypeShape Shape => LlmNodeTypes.Shape;

    /// <summary>模型输入端口，由节点参数指定。</summary>
    public PortName? ModelPort => Parameters?.Model;

    /// <summary>Context 输出由执行器产出，其余动态端口由模型经契约交回。</summary>
    public NodeOutputOrigin OutputOrigin(Port port) =>
        port.Type.Semantics == PortSemantics.Context
            ? NodeOutputOrigin.Executor
            : NodeOutputOrigin.Contract;

    /// <summary>节点声明的工具与系统指令块。</summary>
    public IReadOnlyList<NodeAttributeEntry> Attributes
    {
        get
        {
            List<NodeAttributeEntry> attributes = [];
            if (Parameters?.Tools is { Count: > 0 } tools)
            {
                attributes.Add(new NodeAttributeEntry("工具", string.Join("、", tools)));
            }

            if (Parameters?.SystemPrompt is { Count: > 0 } blocks)
            {
                attributes.Add(new NodeAttributeEntry("系统指令", $"{blocks.Count} 块"));
            }

            return attributes;
        }
    }

    /// <summary>Llm 类型的规则：执行上限、上下文输入与模型端口约束。</summary>
    public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
    {
        if (node.Spec?.MaxExecutions is { } limit && limit < 1)
        {
            fail(scope.Node(node.Label.Value, "MaxExecutions 必须是正整数。"));
        }

        if (Parameters?.PromptInputs.GroupBy(port => port).FirstOrDefault(group => group.Count() > 1) is { } duplicate)
        {
            fail(scope.Node(node.Label.Value, $"PromptInputs 的端口 {duplicate.Key} 重复。"));
        }

        if (Parameters?.ContextInputs.GroupBy(port => port).FirstOrDefault(group => group.Count() > 1) is { } contextDuplicate)
        {
            fail(scope.Node(node.Label.Value, $"ContextInputs 的端口 {contextDuplicate.Key} 重复。"));
        }

        IReadOnlyList<PortName> promptInputs = Parameters?.PromptInputs ?? [];
        foreach (PortName promptInput in promptInputs)
        {
            if (string.IsNullOrWhiteSpace(promptInput.Value))
            {
                fail(scope.Node(node.Label.Value, "PromptInputs 的端口名不能为空。"));
            }
            else if (node.DeclaredInputs.Find(promptInput) is not { } declared)
            {
                fail(scope.Node(node.Label.Value,
                    $"PromptInputs 的端口 {promptInput} 没有在 Inputs 中声明。"));
            }
            else if (declared.Type.Semantics != PortSemantics.Text)
            {
                fail(scope.Node(node.Label.Value,
                    $"PromptInputs 的端口 {promptInput} 类型只能是 Text。"));
            }
        }

        foreach (PortName contextInput in Parameters?.ContextInputs ?? [])
        {
            if (promptInputs.Contains(contextInput))
            {
                fail(scope.Node(node.Label.Value,
                    $"ContextInputs 的端口 {contextInput} 不能同时写入 PromptInputs。"));
            }

            if (node.FindInput(contextInput) is not { } input)
            {
                fail(scope.Node(node.Label.Value,
                    $"ContextInputs 的端口 {contextInput} 没有声明。"));
            }
            else if (input.Type.Semantics != PortSemantics.Context)
            {
                fail(scope.Node(node.Label.Value,
                    $"ContextInputs 的端口 {contextInput} 类型只能是 Context。"));
            }
            else if (!IsBound(node, contextInput))
            {
                fail(scope.Node(node.Label.Value,
                    $"ContextInputs 的端口 {contextInput} 必须经 Bindings 或 From 绑定。"));
            }
        }

        IReadOnlyList<PortName> contextOutputs =
        [
            .. node.Outputs
                .Where(port => port.Type.Semantics == PortSemantics.Context && !port.IsConstant)
                .Select(port => port.Name),
        ];

        if (Parameters?.ContextOutput is { } contextOutput)
        {
            if (Parameters.ContextInputs.Count == 0)
            {
                fail(scope.Node(node.Label.Value,
                    "设置 ContextOutput 时必须同时设置 ContextInputs。"));
            }

            if (contextOutputs.Count == 0)
            {
                fail(scope.Node(node.Label.Value,
                    $"ContextOutput 的端口 {contextOutput} 没有对应的 Context 输出声明。"));
            }
            else if (!contextOutputs.Contains(contextOutput))
            {
                fail(scope.Node(node.Label.Value,
                    $"ContextOutput 的端口 {contextOutput} 必须声明为 Context 输出。"));
            }
        }
        else if (contextOutputs.Count > 0)
        {
            fail(scope.Node(node.Label.Value,
                "声明了 Context 输出时必须设置 ContextOutput 指定承载端口。"));
        }

        if (Parameters?.Model is not { } modelPort)
        {
            fail(scope.Node(node.Label.Value, "Llm 节点必须设置 Model 指定模型输入端口。"));
        }
        else if (node.FindInput(modelPort) is not { } model)
        {
            fail(scope.Node(node.Label.Value,
                $"Llm 节点必须声明模型输入端口 {modelPort.Value}。"));
        }
        else if (model.Type.Semantics != PortSemantics.Text)
        {
            fail(scope.Node(node.Label.Value,
                $"Llm 节点的模型输入 {modelPort.Value} 类型只能是 Text。"));
        }
        else if (model.Optional)
        {
            fail(scope.Node(node.Label.Value,
                $"Llm 节点的模型输入 {modelPort.Value} 不能是可选输入。"));
        }
        else if (node.From.Any(group => group.Links.Any(link => link.Input == modelPort)))
        {
            fail(scope.Node(node.Label.Value,
                $"Llm 节点的模型输入 {modelPort.Value} 只能经 Bindings 提供。"));
        }
        else if (model.Default is not null)
        {
            fail(scope.Node(node.Label.Value,
                $"Llm 节点的模型输入 {modelPort.Value} 不能只依赖默认值。"));
        }

        ToolPortRules.Validate(Parameters, node, Contracts, scope, fail);
    }

    /// <summary>输入端口是否经 Bindings 或 From 显式绑定。</summary>
    private static bool IsBound(NodeSpec node, PortName port) =>
        node.Bindings?.ContainsKey(port) == true
        || node.From.Any(group => group.Links.Any(link => link.Input == port));
}
