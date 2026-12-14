using Kuroe.Kernel.Tasks.Records.Contract;
using Kuroe.Kernel.Tasks.Contract;

namespace Kuroe.Kernel.Control.Contract;

/// <summary>一次提交准备好的流程状态。</summary>
public sealed record FlowSubmission(
    IFlowState State,
    string Title,
    FlowTexts StartTexts,
    IFlowDefinitionRecord? Definition);