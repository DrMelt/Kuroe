using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Maf.Record.Contract;

/// <summary>MAF 流程的存档定义：实现标识、流程名与定义指纹。</summary>
public sealed record MafFlowDefinitionRecord(
    string Implementation,
    string Flow,
    string? Fingerprint = null) : IFlowDefinitionRecord;

/// <summary>MAF 流程的存档状态：开始状态、模型、运行期检查点、未走完的步骤与容器发布次数。</summary>
public sealed record MafFlowStateRecord(
    StartInputs Inputs,
    FlowTexts StartTexts,
    string? Model,
    string? CheckpointSession,
    string? CheckpointId,
    string? CheckpointData,
    IReadOnlyList<string> PendingSteps,
    IReadOnlyList<MafContainerPublicationRecord>? ContainerPublications = null) : IFlowStateRecord;

/// <summary>一个容器的发布次数。</summary>
public sealed record MafContainerPublicationRecord(string Node, int Count);