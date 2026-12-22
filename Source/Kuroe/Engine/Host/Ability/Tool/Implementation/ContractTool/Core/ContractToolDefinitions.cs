using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool;

/// <summary>契约工具的定义：路径、说明与输入 schema。引擎按路径放行，交回能力的端口、形状与触发条件由输入 schema 给出。</summary>
static class ContractToolDefinitions
{
    /// <summary>交回命名端口产出的工具定义，有端口清单时给出端口对象 schema，规则表给出的触发条件摘要写进承载触发的端口。</summary>
    /// <param name="ports">本次执行声明的需交回端口，未声明时为空。</param>
    /// <param name="rules">本次执行请求携带的规则表，未给出时为空。</param>
    public static ToolDefinition Port(IReadOnlyList<ExecutionOutputPort>? ports, ExecutionRuleTable? rules = null)
    {
        ToolInputSchema inputSchema = ports is { Count: > 0 } declared
            ? ContractPortSchemas.Of(declared, rules)
            : ToolInputSchema.FromType(ContractToolJson.Default.PortTextInput);

        return ToolDefinition.WithData(
            new ToolPath(ContractToolPaths.Port),
            "提交或覆盖本执行节点命名输出端口的值。",
            inputSchema,
            ContractToolJson.Default.ContractSubmitData);
    }

    /// <summary>上报本轮无法完成的工具定义。</summary>
    public static ToolDefinition CannotComplete() => ToolDefinition.WithData(
        new ToolPath(ContractToolPaths.CannotComplete),
        "上报本轮无法完成并给出原因。上报后本轮不能交回端口，撤回后才能交回。只在无法完成且必须停止时调用，能完成时直接结束本轮即可，不要调用。",
        ToolInputSchema.FromType(ContractToolJson.Default.CannotCompleteInput),
        ContractToolJson.Default.ContractReportData);

    /// <summary>撤回本轮无法完成上报的工具定义。</summary>
    public static ToolDefinition WithdrawCannotComplete() => ToolDefinition.WithData(
        new ToolPath(ContractToolPaths.WithdrawCannotComplete),
        "撤回本轮的无法完成上报。撤回后才能交回输出端口。",
        ToolInputSchema.Empty,
        ContractToolJson.Default.ContractReportData);

    /// <summary>查看本轮执行契约状态的工具定义。</summary>
    public static ToolDefinition Status() => ToolDefinition.WithData(
        new ToolPath(ContractToolPaths.Status),
        "查看本轮执行契约状态：节点、轮次、节点状态、尚缺的输出端口、输出规则状态与已上报的无法完成原因。",
        ToolInputSchema.Empty,
        ContractToolJson.Default.ContractStatusData);
}
