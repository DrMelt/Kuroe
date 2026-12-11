using System.Text.Json.Serialization;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools;

/// <summary>本轮后续动作：交回端口、撤回无法完成上报或直接收口。</summary>
public enum ContractNextAction
{
    /// <summary>仍缺输出端口，继续交回。</summary>
    [JsonStringEnumMemberName("submit")]
    Submit,

    /// <summary>已上报无法完成，先撤回才能交回。</summary>
    [JsonStringEnumMemberName("withdraw")]
    Withdraw,

    /// <summary>输出端口已齐备，可以直接收口。</summary>
    [JsonStringEnumMemberName("complete")]
    Complete,
}
