using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Host.Ability.Tool;

namespace Kuroe.Host.Ability.Node.Llm;

/// <summary>Llm 节点类型的对外入口：类型名、静态形状与实例建立。Llm 节点由模型执行，收口时交回端口输出。</summary>
public static class LlmNodeTypes
{
    /// <summary>类型名，与流程文件里 Kind 的取值对应。</summary>
    public static NodeKind Name { get; } = new("Llm");

    /// <summary>类型名的文本形式。</summary>
    public static string TypeName { get; } = Name.Value;

    /// <summary>Llm 类型的静态形状：派发执行，输入与输出端口取文本、上下文与信号，
    /// <see cref="PortTypes.Text"/> 与 <see cref="PortTypes.Signal"/> 可配置触发，触发交回时携带是否触发下游的布尔值。模型输入端口由节点参数指定，类型不提供默认端口。</summary>
    public static NodeTypeShape Shape { get; } = new()
    {
        DispatchesExecutions = true,
        AcceptsInferredInputs = true,
        InputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
        OutputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
    };

    /// <summary>按类型专属声明与工具契约建出类型实例，未声明时取默认声明。</summary>
    public static INodeType Create(
        LlmParameters? parameters,
        IToolContractCatalog? contracts = null) =>
        new LlmNodeType(parameters, contracts);
}
