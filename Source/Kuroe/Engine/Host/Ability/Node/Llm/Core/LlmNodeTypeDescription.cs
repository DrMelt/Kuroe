using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.Llm;

/// <summary>Llm 节点的描述契约：字段表与取值到类型实例的转换在此，能力路径与系统指令块的规则在此报出，
/// 未知字段与形状由构造层报出。</summary>
internal sealed class LlmNodeTypeDescription(IToolContractCatalog? contracts = null) : INodeTypeDescription
{
    private const string ModelName = "Model";
    private const string PromptInputsName = "PromptInputs";
    private const string ContextInputsName = "ContextInputs";
    private const string ContextOutputName = "ContextOutput";
    private const string PromptName = "Prompt";
    private const string ToolsName = "Tools";
    private const string SystemPromptName = "SystemPrompt";
    private const string ToolPortsName = "ToolPorts";

    private readonly IToolContractCatalog _contracts = contracts ?? new EmptyToolContractCatalog();

    /// <summary>形状所属的节点类型名。</summary>
    public NodeKind Kind => LlmNodeTypes.Name;

    /// <summary>Llm 类型的静态形状。</summary>
    public NodeTypeShape Shape => LlmNodeTypes.Shape;

    /// <summary>参数段声明的字段与取值形态。</summary>
    public IReadOnlyList<ParameterField> Fields { get; } =
    [
        new(ModelName, ParameterValueKind.Text),
        new(PromptInputsName, ParameterValueKind.Texts),
        new(ContextInputsName, ParameterValueKind.Texts),
        new(ContextOutputName, ParameterValueKind.Text),
        new(PromptName, ParameterValueKind.Text),
        new(ToolsName, ParameterValueKind.Texts),
        new(SystemPromptName, ParameterValueKind.Texts),
        new(ToolPortsName, ParameterValueKind.MapMap),
    ];

    /// <summary>读出参数段并建出类型实例。</summary>
    public INodeType Read(IParameterReader values, ValidationMessageHandler fail)
    {
        PortName? model = null;
        if (!values.Has(ModelName))
        {
            fail("字段 Model 必须设置，用于指定模型输入端口。");
        }
        else if (values.Text(ModelName) is { Length: > 0 } modelName)
        {
            model = new PortName(modelName);
        }
        else
        {
            fail("字段 Model 不能为空。");
        }

        if (!values.Has(PromptInputsName))
        {
            fail("字段 PromptInputs 必须设置，空数组表示没有输入进入模型上下文。");
        }

        IReadOnlyList<PortName> promptInputs =
        [
            .. values.Texts(PromptInputsName).Select(name => new PortName(name)),
        ];

        IReadOnlyList<PortName> contextInputs =
        [
            .. values.Texts(ContextInputsName).Select(name => new PortName(name)),
        ];

        PortName? contextOutput = null;
        if (values.Has(ContextOutputName))
        {
            if (values.Text(ContextOutputName) is { Length: > 0 } output)
            {
                contextOutput = new PortName(output);
            }
            else
            {
                fail("字段 ContextOutput 不能为空。");
            }
        }

        IReadOnlyList<string> tools = values.Texts(ToolsName);
        foreach (string tool in tools)
        {
            if (ToolPath.InvalidReason(tool) is { } reason)
            {
                fail(reason);
            }
        }

        IReadOnlyList<string> systemPrompt = values.Texts(SystemPromptName);
        if (systemPrompt.Any(string.IsNullOrWhiteSpace))
        {
            fail("系统指令块不能为空。");
        }

        return LlmNodeTypes.Create(new LlmParameters
        {
            Model = model,
            PromptInputs = promptInputs,
            ContextInputs = contextInputs,
            ContextOutput = contextOutput,
            Prompt = values.Text(PromptName),
            Tools = [.. tools.Select(tool => new ToolPath(tool))],
            SystemPrompt = systemPrompt,
            ToolPorts = values.MappingMaps(ToolPortsName),
        }, _contracts);
    }
}
