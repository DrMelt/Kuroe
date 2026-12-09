using Kuroe.Kernel.Execution.Shared.Contract;



namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>契约工具回执的模型可见文本：本轮还需交回的产出，各契约入口共用一份措辞。</summary>
static class ContractReceipts
{
    /// <summary>本轮仍需交回的产出；已上报无法完成时说明撤回后才能交回，未缺时说明已齐备。</summary>
    public static string Needs(ExecutionStatus status)
    {
        bool cannotComplete = status.CannotComplete is not null;
        if (status.OutstandingOutputs.Count == 0)
        {
            return cannotComplete ? "撤回后才能以本轮产出收口。" : "本轮产出已齐备。";
        }

        string ports = string.Join('、', status.OutstandingOutputs.Select(name => $"「{name}」"));

        return cannotComplete
            ? $"撤回后才能交回：端口{ports}。"
            : $"本轮仍需交回：端口{ports}。";
    }
}