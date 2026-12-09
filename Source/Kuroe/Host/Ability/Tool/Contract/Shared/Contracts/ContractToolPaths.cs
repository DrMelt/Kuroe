namespace Kuroe.Host.Ability.Tool.Contract.Shared.Contracts;

/// <summary>执行节点与模型之间的契约定义：交回产出、上报与撤回无法完成、查看本轮状态四个工具的路径。
/// 工具载体按工具契约声明函数，派发执行的类型按需交回的输出端口放行交回能力，上报与查看所有执行节点放行。</summary>
public static class ContractToolPaths
{
    /// <summary>交回命名端口产出的工具路径，声明文本或信号输出端口的执行节点放行。</summary>
    public const string Port = "SubmitPortValues";

    /// <summary>上报本轮无法完成的工具路径，所有执行节点放行。</summary>
    public const string CannotComplete = "ReportCannotComplete";

    /// <summary>撤回本轮无法完成的上报的工具路径，所有执行节点放行。</summary>
    public const string WithdrawCannotComplete = "WithdrawCannotComplete";

    /// <summary>查看本轮执行契约状态的工具路径，所有执行节点放行。</summary>
    public const string Status = "GetStatus";
}
