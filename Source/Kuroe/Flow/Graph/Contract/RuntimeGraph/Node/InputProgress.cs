using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;
using Kuroe.Flow.Graph.Contract.StaticGraph;

using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;

/// <summary>一个容器实例内节点的运行期进展：实例标识、已消费版本、执行次数、上次启动组、重跑意图、阻塞原因、重新执行目标、当前发布与发布历史。
/// 发布是不可变快照，进展由节点在发布与作废点改动，读写都要求持有任务串行锁。</summary>
public sealed class InputProgress(TimeProvider time, InstanceId? instance = null) : IInputProgress
{
    private readonly Dictionary<ConsumptionKey, long> _consumed = [];
    private readonly List<PublishedPorts> _history = [];

    /// <summary>当前实例标识。</summary>
    public InstanceId Instance { get; private set; } = instance ?? InstanceId.Root;

    /// <summary>恢复当前实例标识。</summary>
    public void RestoreInstance(InstanceId value) => Instance = value;

    /// <summary>当前实例的阻塞原因。</summary>
    public NodeBlock? Block { get; set; }

    /// <summary>当前实例的重新执行目标。</summary>
    public List<NodePath> RerunTargets { get; } = [];

    /// <summary>最近一次发布的版本，作废后不回退。</summary>
    public long Revision { get; private set; }

    /// <summary>已启动、已交付或已发布的次数。</summary>
    public int Executions { get; private set; }

    /// <summary>上一次激活使用的输入侧组序号，强制重跑按它装配输入。</summary>
    public int? LastInputGroup { get; private set; }

    /// <summary>重新执行作废后要求越过就绪条件重启一次。</summary>
    public bool ForceRerun { get; private set; }

    /// <summary>最近一次发布，未发布或作废后为空。</summary>
    public Publication? Publication { get; private set; }

    /// <summary>全部发布历史，按发生顺序，作废不影响历史。</summary>
    public IReadOnlyList<PublishedPorts> History => _history;

    /// <summary>是否已经发布过产出。</summary>
    public bool Published => Publication is not null;

    /// <summary>已消费版本的登记。</summary>
    public IReadOnlyDictionary<ConsumptionKey, long> Consumed => _consumed;

    /// <summary>下一次发布的版本。</summary>
    public long NextRevision() => Revision + 1;

    /// <summary>记一次启动或交付。</summary>
    public void Started() => Executions++;

    /// <summary>记下本次激活使用的输入侧组序号。</summary>
    public void RecordGroup(int group) => LastInputGroup = group;

    /// <summary>登记一次发布，版本取发布的版本，同时记入发布历史。</summary>
    public void Publish(Publication publication)
    {
        Revision = publication.Revision;
        Publication = publication;
        _history.Add(new PublishedPorts(publication, time.GetUtcNow()));
    }

    /// <summary>作废发布，版本与执行次数保持不变。</summary>
    public void Invalidate() => Publication = null;

    /// <summary>记下重跑意图。</summary>
    public void RequestRerun() => ForceRerun = true;

    /// <summary>重跑意图已消耗。</summary>
    public void ClearRerun() => ForceRerun = false;

    /// <inheritdoc/>
    public long ConsumedRevision(ConsumptionKey key) => _consumed.GetValueOrDefault(key);

    /// <inheritdoc/>
    public void Consume(InputGroup group, IReadinessSources sources)
    {
        foreach (InputBinding binding in group.Bindings)
        {
            _consumed[binding.Key()] = sources.Source(binding.Source).Revision;
        }
    }

    /// <summary>按存档回填发布历史，不改变当前活动发布。</summary>
    public void RestoreHistory(IReadOnlyList<PublishedPorts> history)
    {
        _history.Clear();
        _history.AddRange(history);
    }

    /// <summary>按存档回填版本、次数、上次启动组、重跑意图、已消费版本与活动发布。</summary>
    public void Restore(
        long revision,
        int executions,
        int? lastInputGroup,
        bool rerun,
        IEnumerable<KeyValuePair<ConsumptionKey, long>> consumed,
        long? activePublicationRevision,
        NodeBlock? block = null,
        IReadOnlyList<NodePath>? rerunTargets = null)
    {
        Revision = revision;
        Executions = executions;
        LastInputGroup = lastInputGroup;
        ForceRerun = rerun;
        Block = block;
        RerunTargets.Clear();
        RerunTargets.AddRange(rerunTargets ?? []);
        Publication = activePublicationRevision is { } active
            ? _history.FirstOrDefault(entry => entry.Publication.Revision == active)?.Publication
            : null;
        _consumed.Clear();
        foreach ((ConsumptionKey key, long value) in consumed)
        {
            _consumed[key] = value;
        }
    }

    /// <summary>没有输出端口的发布只保留版本，历史为空。</summary>
    public void RestoreEmptyPublication(long revision) =>
        Publication = new Publication(
            revision,
            new Dictionary<PortName, bool>(),
            new Dictionary<PortName, IReadOnlyList<ContextValue>>());
}
