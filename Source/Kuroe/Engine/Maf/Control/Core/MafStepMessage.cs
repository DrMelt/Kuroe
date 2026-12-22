using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>MAF 流程节点之间传递的消息：来源节点、发布版本与它交回的端口文本。</summary>
internal sealed record MafStepMessage(MafNodeId Step, IReadOnlyList<MafStepOutput> Outputs)
{
    /// <summary>本次发布的版本，0 表示开始消息。</summary>
    public PublicationRevision Revision { get; init; }

    /// <summary>发布节点所属实例。</summary>
    public MafInstanceId Instance { get; init; } = MafInstanceId.Root;
}