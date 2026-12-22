using Kuroe.Flow.Graph.Contract.StaticGraph;


namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;

/// <summary>判定要读的目标自身状态：已消费版本、执行次数、产出发布与恢复重派意图。</summary>
public interface IInputProgress
{
    /// <summary>某来源端口绑定已消费的版本，未消费过为零。</summary>
    long ConsumedRevision(ConsumptionKey key);

    /// <summary>登记一组绑定的当前版本，这一组视为已消费。</summary>
    void Consume(InputGroup group, IReadinessSources sources);

    /// <summary>已启动、已交付或已发布的次数。</summary>
    int Executions { get; }

    /// <summary>是否已经发布过产出。</summary>
    bool Published { get; }

    /// <summary>中断恢复要求在恢复时越过就绪条件重新派发一次。</summary>
    bool ResumePending { get; }
}
