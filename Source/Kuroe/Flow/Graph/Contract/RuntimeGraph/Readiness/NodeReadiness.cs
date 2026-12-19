using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Flow.Graph.Contract.StaticGraph;

using Kuroe.FlowDescription.Definition.Contract.Node;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;

/// <summary>输入侧的就绪判定：纯函数读取方案与运行期状态，不改状态。
/// 组间任一齐备即启动，组内全部齐备；静态输入绑定的运行期常量全部发布后才进入启动判定；
/// <see cref="NodeEmission.Once"/> 节点发布后不再启动；达到执行次数上限后不再启动。<see cref="PortMode.Trigger"/> 绑定不满足门控条件的组不驱动。
/// 只门控的绑定参与齐备与抑制，不参与新版本驱动。</summary>
public static class NodeReadiness
{
    /// <summary>这一绑定是否满足触发门控条件。普通端口与节点级绑定恒放行。</summary>
    public static bool Admits(this InputBinding binding, ISourceState source) =>
        !binding.CarriesTrigger || binding.SourcePort is not { } port
        || binding.Condition.Accepts(source.Triggers(port));

    /// <summary>组内是否存在不满足触发条件的 <see cref="PortMode.Trigger"/> 绑定。</summary>
    public static bool Suppressed(this InputGroup group, IReadinessSources sources) =>
        group.Bindings.Any(binding => !binding.Admits(sources.Source(binding.Source)));

    /// <summary>第一个齐备的组序号，没有齐备的组时为空。</summary>
    public static int? AvailableGroup(this NodeInputPlan plan, IReadinessSources sources)
    {
        for (int index = 0; index < plan.Groups.Count; index++)
        {
            if (plan.Groups[index].Bindings.All(binding => sources.Source(binding.Source).Released))
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>是否可启动：静态启动条件全部发布、<see cref="NodeEmission.Once"/> 节点尚未发布、执行次数未达上限，
    /// 且有恢复重派意图、静态输入启动条件或存在驱动来源有新版本的齐备组。</summary>
    public static bool Ready(this NodeInputPlan plan, IInputProgress progress, IReadinessSources sources) =>
        plan.StartMode != NodeStartMode.External
        && plan.StaticBindings.All(binding => sources.Source(binding.Source).Released)
        && (plan.Emission != NodeEmission.Once || !progress.Published)
        && progress.Executions < plan.MaxExecutions
        && (progress.ResumePending
            || plan.StaticOnly && progress.Executions == 0
            || plan.DrivenGroup(progress, sources) is not null);

    /// <summary>第一个由来源新版本驱动且未被 <see cref="PortMode.Trigger"/> 抑制的齐备组序号，没有这样的组时为空。</summary>
    public static int? DrivenGroup(this NodeInputPlan plan, IInputProgress progress, IReadinessSources sources)
    {
        for (int index = 0; index < plan.Groups.Count; index++)
        {
            if (DrivesNewVersion(plan.Groups[index], progress, sources) && !plan.Groups[index].Suppressed(sources))
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>第一个有驱动来源新版本但存在不满足触发条件绑定的齐备组，没有这样的组时为空。</summary>
    public static InputGroup? SuppressedGroup(
        this NodeInputPlan plan,
        IInputProgress progress,
        IReadinessSources sources) =>
        plan.Groups.FirstOrDefault(group => DrivesNewVersion(group, progress, sources) && group.Suppressed(sources));

    /// <summary>组是否齐备且驱动绑定有新版本，组内有信号驱动绑定时只认信号来源。</summary>
    private static bool DrivesNewVersion(InputGroup group, IInputProgress progress, IReadinessSources sources) =>
        group.Bindings.All(binding => sources.Source(binding.Source).Released)
        && (group.DrivenBySignals
            ? group.Signals.Any(binding => Fresh(binding, progress, sources))
            : group.DrivingBindings.Any(binding => Fresh(binding, progress, sources)));

    /// <summary>一条绑定相对已消费版本是否有新版本。</summary>
    private static bool Fresh(InputBinding binding, IInputProgress progress, IReadinessSources sources)
    {
        ISourceState source = sources.Source(binding.Source);

        return source.Released && source.Revision > progress.ConsumedRevision(binding.Key());
    }
}
