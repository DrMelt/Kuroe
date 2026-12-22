using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>流程模板详情的状态查询工具。只读，不产生状态改动。</summary>
public sealed class FlowDetailKuroeInfoTool(IFlowTemplateCatalog flows)
{
    /// <summary>查看指定流程展开节点表的函数定义。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("KuroeInfo/GetFlow"),
        "查看指定流程的展开节点表：模型、节点类型名与要求。",
        ToolInputSchema.FromType(KuroeInfoToolJson.Default.GetFlowInput),
        KuroeInfoToolJson.Default.FlowData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } =
        ToolFunction.Bind(Definition, KuroeInfoToolJson.Default.GetFlowInput, input => Show(flows, input));

    private static ErrorOr<ToolPayload> Show(IFlowTemplateCatalog flows, GetFlowInput input)
    {
        if (string.IsNullOrWhiteSpace(input.FlowName))
        {
            return ToolErrors.Argument("缺少流程名。");
        }

        ErrorOr<FlowName> flowName = FlowName.Create(input.FlowName);
        if (flowName.IsError)
        {
            return flowName.ErrorsOrEmptyList;
        }

        if (input.Engine is { Length: > 0 } engine)
        {
            ErrorOr<FlowTemplateView> found =
                flows.Find(flowName.Value, new FlowImplementation(engine.Trim()));
            if (found.IsError)
            {
                return found.ErrorsOrEmptyList;
            }

            return ToolDataJson.Payload(
                new FlowData([FlowInfoView.Detail(found.Value)]),
                KuroeInfoToolJson.Default.FlowData);
        }

        IReadOnlyList<FlowTemplateView> all = flows.FindAll(flowName.Value);
        if (all.Count == 0)
        {
            return FlowErrors.FlowNotFound(flowName.Value.Value);
        }

        return ToolDataJson.Payload(
            new FlowData([.. all.Select(FlowInfoView.Detail)]),
            KuroeInfoToolJson.Default.FlowData);
    }
}