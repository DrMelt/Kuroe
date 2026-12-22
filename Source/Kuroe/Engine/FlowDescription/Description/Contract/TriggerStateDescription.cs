namespace Kuroe.FlowDescription.Description.Contract;

/// <summary>输出端口本轮触发状态的描述取值：交回的产出是否驱动下游。未写状态时按触发。</summary>
public enum TriggerStateDescription
{
    /// <summary>本轮产出触发下游。</summary>
    Fired,

    /// <summary>本轮产出只刷新内容，不触发下游。</summary>
    Unfired,
}