using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>契约工具源：按执行创建交回、上报、撤回与状态查询函数。</summary>
public sealed class ContractToolSource : IToolSource
{
    /// <summary>契约工具的全部定义。</summary>
    public static IReadOnlyList<ToolDefinition> AllDefinitions { get; } =
    [
        ContractToolDefinitions.Port(null),
        ContractToolDefinitions.CannotComplete(),
        ContractToolDefinitions.WithdrawCannotComplete(),
        ContractToolDefinitions.Status(),
    ];

    /// <inheritdoc/>
    public IReadOnlyList<ToolDefinition> Definitions => AllDefinitions;

    /// <inheritdoc/>
    public IReadOnlyList<ToolFunction> Create(ToolContext context) =>
    [
        new PortTool(context.Requests, ContractPorts.DeclaredPorts(context.Ports.Outputs)).Function,
        new CannotCompleteTool(context.Requests).Function,
        new WithdrawCannotCompleteTool(context.Requests).Function,
        new StatusTool(context.Requests, context.Attempt, context.MaxAttempts).Function,
    ];
}
