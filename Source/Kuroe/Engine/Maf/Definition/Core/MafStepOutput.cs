using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Maf.Definition;

/// <summary>一条上游产出：来源节点、端口、文本与触发位，随消息在节点之间传递。</summary>
public sealed record MafStepOutput(MafNodeId Step, PortName Port, string Text)
{
    /// <summary>本次产出是否触发。</summary>
    public bool Fires { get; init; } = true;

    /// <summary>Context 端口透传的内容，非 Context 端口为空。</summary>
    public IReadOnlyList<MafContextValue> Context { get; init; } = [];

    /// <summary>产出所属的步骤发布版本，0 表示未给出。</summary>
    public PublicationRevision Revision { get; init; }
}