using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Control.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>流程模板列表的状态查询工具。只读，不产生状态改动。</summary>
public sealed class FlowListKuroeInfoTool(IFlowTemplateCatalog flows)
{
    /// <summary>列出流程模板的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/ListFlows"),
        "列出流程模板：流程名、引擎、执行节点路径与说明。",
        ToolInputSchema.Empty,
        KuroeInfoToolJson.Default.FlowsData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } = ToolFunction.Bind(Definition, () => List(flows));

    private static ErrorOr<ToolPayload> List(IFlowTemplateCatalog flows) =>
        ToolDataJson.Payload(
            new FlowsData(
                [
                    .. flows.All().Select(flow => new FlowListItemData(
                        flow.Name,
                        flow.Engine,
                        flow.Description,
                        [.. flow.Steps.Select(step => step.Label)])),
                ]),
            KuroeInfoToolJson.Default.FlowsData);
}