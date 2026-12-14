using Kuroe.Flow.Graph.Contract.Graph.Records;
using System.Text.Json.Serialization;

namespace Kuroe.Flow.Persistence.Serialization.Graph;

/// <summary>图流程定义的存档形状。</summary>
internal sealed record GraphFlowDefinitionData(string? Name, string? Nodes, string? Flow);

/// <summary>图流程状态的存档形状。</summary>
internal sealed record GraphFlowStateData(
    TaskStartData? Start,
    List<NodeData>? Nodes,
    List<PortPublicationData>? Ports,
    SchedulerSeedData? Pending,
    List<ExecutionInstanceData> ExecutionInstances);

/// <summary>一次执行所属实例的形状。</summary>
internal sealed record ExecutionInstanceData(int Execution, InstanceData? Instance);

/// <summary>容器实例的结构：父实例、容器路径与序号。根实例的父实例与容器路径为空。</summary>
internal sealed record InstanceData(
    InstanceData? Parent,
    NodePathData? ContainerPath,
    int? Sequence);

/// <summary>任务开始状态的形状。</summary>
internal sealed record TaskStartData(List<StartInputData>? Inputs, Dictionary<string, string>? StartTexts);

/// <summary>开始输入的形状。</summary>
internal sealed record StartInputData(string? Port, string? Text);

/// <summary>节点记录的形状。公共进展与阻塞都在 Common 里，容器另带实例记录。</summary>
internal sealed record NodeData(
    string? Kind,
    NodePathData? Path,
    NodeCommonData? Common,
    List<ContainerInstanceData>? Instances = null,
    InstanceData? CurrentInstance = null);

/// <summary>旧容器实例的形状。</summary>
internal sealed record ContainerInstanceData(
    InstanceData? Id,
    List<InstanceNodeData> Nodes,
    Dictionary<string, string>? InputTexts = null);

/// <summary>旧实例中一个节点的形状。</summary>
internal sealed record InstanceNodeData(
    NodePathData? Path,
    NodeCommonData? Common,
    List<PortPublicationData> Ports);

/// <summary>节点阻塞原因的形状。</summary>
internal sealed record NodeBlockData(string? Summary, int? Execution, DateTimeOffset? At);

/// <summary>节点公共状态的形状。</summary>
internal sealed record NodeCommonData(
    long Revision,
    int Executions,
    int? LastInputGroup,
    List<ConsumedRevisionData>? Consumed,
    long? ActivePublicationRevision,
    bool ForceRerun,
    InstanceData? Instance,
    NodeBlockData? Block = null,
    [property: JsonPropertyName("ReworkTargets")] List<NodePathData>? RerunTargets = null);

/// <summary>一次发布在一个输出端口上的形状。</summary>
internal sealed record PortPublicationData(
    NodePathData? Node,
    string? Port,
    long Revision,
    DateTimeOffset At,
    bool Trigger,
    List<PublicationValueData>? Values);

/// <summary>发布内容的形状。</summary>
internal sealed record PublicationValueData(ContextSourceData? Origin, string? Text);

/// <summary>已消费版本的形状。</summary>
internal sealed record ConsumedRevisionData(NodePathData? Source, string? Port, long Revision);

/// <summary>节点路径的形状。</summary>
internal sealed record NodePathData(List<string>? Levels);

/// <summary>输入取值出处的形状。</summary>
internal sealed record ContextSourceData(
    ContextSourceKind Kind,
    int? Execution,
    NodePathData? Node,
    string? Port);

/// <summary>调度种子的形状。</summary>
internal sealed record SchedulerSeedData(List<NodePathData>? Targets);
