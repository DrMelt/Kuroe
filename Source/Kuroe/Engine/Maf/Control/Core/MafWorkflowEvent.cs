using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>MAF 运行产生的事件。</summary>
internal abstract record MafWorkflowEvent;

/// <summary>步骤开始运行。</summary>
internal sealed record MafStepStarted(MafStep Step, MafInstanceId Instance) : MafWorkflowEvent;

/// <summary>步骤完成运行。</summary>
internal sealed record MafStepCompleted(MafStep Step, MafInstanceId Instance) : MafWorkflowEvent;

/// <summary>步骤运行失败。</summary>
internal sealed record MafStepFailed(MafStep Step, string Reason, MafInstanceId Instance) : MafWorkflowEvent;

/// <summary>容器发布输出，给出发布版本。</summary>
internal sealed record MafContainerPublished(
    MafContainer Container,
    PublicationRevision Revision,
    MafInstanceId Instance) : MafWorkflowEvent;

/// <summary>容器发布节点失败。</summary>
internal sealed record MafContainerFailed(
    MafContainer Container,
    string Reason,
    MafInstanceId Instance) : MafWorkflowEvent;

/// <summary>流程运行失败。</summary>
internal sealed record MafWorkflowFailed(string Reason) : MafWorkflowEvent;