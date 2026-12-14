using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.Graph.Record;

/// <summary>一个节点在任务内的持久状态。公共部分与节点类型专属状态分开。</summary>
public abstract record NodeRecord(NodePath Path, NodeCommonRecord Common);

/// <summary>各节点共有的持久状态：输入侧进展与当前活动发布版本。</summary>
public sealed record NodeCommonRecord(
    long Revision,
    int Executions,
    int? LastInputGroup,
    IReadOnlyList<ConsumedRevisionRecord> Consumed,
    long? ActivePublicationRevision,
    bool ForceRerun,
    InstanceId Instance,
    NodeBlock? Block = null,
    IReadOnlyList<NodePath>? RerunTargets = null);

/// <summary>一次发布在一个输出端口上的持久记录。</summary>
public sealed record PortPublicationRecord(
    NodePath Node,
    PortName Port,
    long Revision,
    DateTimeOffset At,
    bool Trigger,
    IReadOnlyList<PublicationValueRecord> Values);

/// <summary>发布内容的一段取值：出处与文本。</summary>
public sealed record PublicationValueRecord(
    ContextSourceRecord Origin,
    string Text);

/// <summary>一条已消费版本：来源节点、来源端口与消费到的版本。来源节点为空表示流程开始端口。</summary>
public sealed record ConsumedRevisionRecord(
    NodePath? Source,
    PortName? Port,
    long Revision);

/// <summary>派发执行节点的持久状态。</summary>
public sealed record ExecutableNodeRecord(
    NodePath Path,
    NodeCommonRecord Common)
    : NodeRecord(Path, Common);

/// <summary>容器的持久状态。内容就绪由成员状态推导，不单独保存。旧实例保留子树节点记录。</summary>
public sealed record ContainerNodeRecord(
    NodePath Path,
    NodeCommonRecord Common,
    IReadOnlyList<ContainerInstanceRecord> Instances,
    InstanceId? CurrentInstance = null)
    : NodeRecord(Path, Common);

/// <summary>一个旧容器实例：标识、Constant 转发输入文本与子树节点的公共进展。</summary>
public sealed record ContainerInstanceRecord(
    InstanceId Id,
    IReadOnlyList<InstanceNodeRecord> Nodes,
    IReadOnlyDictionary<PortName, string> InputTexts);

/// <summary>旧实例中一个节点的路径与公共进展。</summary>
public sealed record InstanceNodeRecord(
    NodePath Path,
    NodeCommonRecord Common,
    IReadOnlyList<PortPublicationRecord> Ports);
