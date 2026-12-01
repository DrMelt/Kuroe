using Kuroe.FlowDescription.Description.Shared.Reporting;
using Kuroe.FlowDescription.Definition.Shared.Validation;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Host.Ability.Tool;

namespace Kuroe.Host.Ability.Node.Llm;

/// <summary>Llm 类型：由模型执行并交回端口产出。运行期对象由引擎按形状建立，类型专属声明封在实例里。</summary>
public sealed class LlmNodeType(
    LlmParameters? parameters,
    IToolContractCatalog? contracts = null)
    : INodeType, INodeTypeValidation
{
    /// <summary>本节点的类型专属声明，未声明时为空。</summary>
    public LlmParameters? Parameters { get; } = parameters;

    /// <summary>装载期可用的工具契约，未经过工具装配时为空。</summary>
    private IToolContractCatalog? Contracts { get; } = contracts;

    /// <summary>类型名。</summary>
    public NodeKind Kind => LlmNodeTypes.Name;

    /// <summary>Llm 类型的静态形状。</summary>
    public NodeTypeShape Shape => LlmNodeTypes.Shape;

    /// <summary>模型名静态输入端口。</summary>
    public PortName? ModelPort => LlmNodeTypes.ModelPort;

    /// <summary>工具路径变量映射到的输入端口，按名读取，不进入执行内容。</summary>
    public IReadOnlyCollection<PortName> ParameterPorts =>
        [.. (Parameters?.ToolPorts.Values ?? [])
            .SelectMany(ports => ports.Values)
            .Select(name => new PortName(name))];

    /// <summary>节点声明的工具与系统指令块。</summary>
    public IReadOnlyList<NodeAttribute> Attributes
    {
        get
        {
            List<NodeAttribute> attributes = [];
            if (Parameters?.Tools is { Count: > 0 } tools)
            {
                attributes.Add(new NodeAttribute("工具", string.Join("、", tools)));
            }

            if (Parameters?.SystemPrompt is { Count: > 0 } blocks)
            {
                attributes.Add(new NodeAttribute("系统指令", $"{blocks.Count} 块"));
            }

            return attributes;
        }
    }

    /// <summary>Llm 类型的规则：执行上限与模型端口约束。</summary>
    public void Validate(NodeSpec node, NodeScope scope, ValidationErrorHandler fail)
    {
        if (node.Spec?.MaxExecutions is { } limit && limit < 1)
        {
            fail(scope.Node(node.Label.Value, "MaxExecutions 必须是正整数。"));
        }

        if (node.FindInput(LlmNodeTypes.ModelPort) is not { } model)
        {
            fail(scope.Node(node.Label.Value,
                $"Llm 节点必须声明输入端口 {LlmNodeTypes.ModelPort.Value}，作为执行使用的模型配置。"));
        }
        else if (model.Type != PortTypes.Text)
        {
            fail(scope.Node(node.Label.Value,
                $"Llm 节点的模型输入 {LlmNodeTypes.ModelPort.Value} 类型只能是 Text。"));
        }
        else if (node.From.Any(group => group.Links.Any(link => link.Input == LlmNodeTypes.ModelPort)))
        {
            fail(scope.Node(node.Label.Value,
                $"Llm 节点的模型输入 {LlmNodeTypes.ModelPort.Value} 只能经 Bindings 提供。"));
        }

        ToolPortRules.Validate(Parameters, node, Contracts, scope, fail);
    }
}
