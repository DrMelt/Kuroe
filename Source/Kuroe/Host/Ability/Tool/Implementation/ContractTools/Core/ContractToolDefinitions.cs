using Kuroe.Host.Ability.Tool.Contract.Shared.Contracts;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Rules;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>契约工具的定义：路径、说明与参数。引擎按路径放行，交回能力的端口、形状与触发条件由参数 schema 给出。</summary>
static class ContractToolDefinitions
{
    /// <summary>交回命名端口产出的工具定义，有端口清单时给出参数 schema，规则表给出的触发条件摘要写进承载触发的端口。</summary>
    /// <param name="ports">本次执行声明的需交回端口，未声明时为空。</param>
    /// <param name="rules">本次执行请求携带的规则表，未给出时为空。</param>
    public static ToolDefinition Port(IReadOnlyList<ExecutionOutputPort>? ports, ExecutionRuleTable? rules = null) => new(
        new ToolPath(ContractToolPaths.Port),
        "提交或覆盖本执行节点命名输出端口的值。",
        [ports is { Count: > 0 } declared
            ? ToolParameterFactory.Schema(
                new ToolName("valuesJson"),
                "端口名到值的 JSON 对象",
                ContractPortSchemas.Of(declared, rules),
                required: true)
            : ToolParameterFactory.Text(new ToolName("valuesJson"), "端口名到值的 JSON 对象", required: true)])
    {
        ReturnSchema = ContractToolSchemas.Port,
    };

    /// <summary>上报本轮无法完成的工具定义。</summary>
    public static ToolDefinition CannotComplete() => new(
        new ToolPath(ContractToolPaths.CannotComplete),
        "上报本轮无法完成并给出原因。上报后本轮不能交回端口，撤回后才能交回。只在无法完成且必须停止时调用，能完成时直接结束本轮即可，不要调用。",
        [ToolParameterFactory.Text(new ToolName("reason"), "无法完成的原因", required: true)])
    {
        ReturnSchema = ContractToolSchemas.CannotComplete,
    };

    /// <summary>撤回本轮无法完成上报的工具定义。</summary>
    public static ToolDefinition WithdrawCannotComplete() => new(
        new ToolPath(ContractToolPaths.WithdrawCannotComplete),
        "撤回本轮的无法完成上报。撤回后才能交回输出端口。",
        [])
    {
        ReturnSchema = ContractToolSchemas.Withdraw,
    };

    /// <summary>查看本轮执行契约状态的工具定义。</summary>
    public static ToolDefinition Status() => new(
        new ToolPath(ContractToolPaths.Status),
        "查看本轮执行契约状态：节点、轮次、节点状态、尚缺的输出端口、输出规则状态与已上报的无法完成原因。",
        [])
    {
        ReturnSchema = ContractToolSchemas.Status,
    };
}
