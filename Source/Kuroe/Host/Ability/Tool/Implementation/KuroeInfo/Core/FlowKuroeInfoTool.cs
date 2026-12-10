using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>流程模板的状态查询工具。只读，不产生状态改动。</summary>
public sealed class FlowKuroeInfoTool : ITool
{
    private readonly IFlowTemplateCatalog _flows;

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    private static readonly ToolDefinition ListFlows = new(
        new ToolPath("KuroeInfo/ListFlows"),
        "列出流程模板：流程名、引擎、执行节点路径与说明。",
        [])
    {
        ReturnSchema = KuroeInfoToolSchemas.Flows,
    };

    private static readonly ToolDefinition GetFlow = new(
        new ToolPath("KuroeInfo/GetFlow"),
        "查看指定流程的展开节点表：模型、节点类型名与要求。",
        [
            ToolParameterFactory.Text(new ToolName("flowName"), "要查看的流程名", required: true),
            ToolParameterFactory.Text(new ToolName("engine"), "流程实现，如 graph 或 maf；省略时列出全部实现", required: false),
        ])
    {
        ReturnSchema = KuroeInfoToolSchemas.Flow,
    };

    /// <summary>用流程模板目录建立载体。</summary>
    public FlowKuroeInfoTool(IFlowTemplateCatalog flows)
    {
        _flows = flows;
        Functions =
        [
            ListFlows.BindData(_ => List()),
            GetFlow.BindData(Show),
        ];
    }

    private ErrorOr<ToolPayload> List() =>
        ToolDataJson.Payload(
            new FlowsData(
                [
                    .. _flows.All().Select(flow => new FlowListItemData(
                        flow.Name,
                        flow.Engine,
                        flow.Description,
                        [.. flow.Steps.Select(step => step.Label)])),
                ]),
            KuroeInfoToolJson.Default.FlowsData);

    private ErrorOr<ToolPayload> Show(ToolArguments arguments)
    {
        string? name = arguments.Text(new ToolName("flowName"));
        if (string.IsNullOrWhiteSpace(name))
        {
            return ToolErrors.Argument("缺少流程名。");
        }

        ErrorOr<FlowName> flowName = FlowName.Create(name);
        if (flowName.IsError)
        {
            return flowName.ErrorsOrEmptyList;
        }

        if (arguments.Text(new ToolName("engine")) is { Length: > 0 } engine)
        {
            ErrorOr<FlowTemplateView> found =
                _flows.Find(flowName.Value, new FlowImplementation(engine.Trim()));
            if (found.IsError)
            {
                return found.ErrorsOrEmptyList;
            }

            return ToolDataJson.Payload(
                new FlowData([FlowDetail(found.Value)]),
                KuroeInfoToolJson.Default.FlowData);
        }

        IReadOnlyList<FlowTemplateView> all = _flows.FindAll(flowName.Value);
        if (all.Count == 0)
        {
            return FlowErrors.FlowNotFound(flowName.Value.Value);
        }

        return ToolDataJson.Payload(
            new FlowData([.. all.Select(FlowDetail)]),
            KuroeInfoToolJson.Default.FlowData);
    }

    /// <summary>一个流程模板的展示对象。</summary>
    private static FlowDetailData FlowDetail(FlowTemplateView flow) =>
        new(
            flow.Name,
            flow.Engine,
            flow.Description,
            [.. flow.StartPorts.Select(port => port.Label)],
            [
                .. flow.Groups.Select(group => new FlowGroupData(
                    group.Path,
                    group.Label,
                    group.TypeName,
                    group.ParentGroupPath,
                    PortNames(group.Inputs),
                    PortNames(group.Outputs))),
            ],
            [
                .. flow.Steps.Select(step => new FlowStepData(
                    step.Path,
                    step.Label,
                    step.Kind,
                    step.Model,
                    step.GroupPath,
                    [.. step.Attributes.Select(attribute => new FlowAttributeData(attribute.Name, attribute.Value))],
                    [.. step.SourceBindings],
                    PortNames(step.Inputs),
                    PortNames(step.Outputs))),
            ]);

    /// <summary>端口名数组。</summary>
    private static IReadOnlyList<string> PortNames(IReadOnlyList<FlowPortView> ports) =>
        [.. ports.Select(port => port.Name)];
}
