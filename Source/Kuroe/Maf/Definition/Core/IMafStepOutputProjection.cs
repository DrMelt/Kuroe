using Kuroe.Kernel.Execution.Shared.State;

namespace Kuroe.Maf.Definition;

/// <summary>步骤输出投影：执行收口后把执行产出或输入转发成步骤消息。未登记投影时直接使用执行契约输出。</summary>
public interface IMafStepOutputProjection
{
    /// <summary>按本次执行与输入给出步骤输出。</summary>
    IReadOnlyList<MafStepOutput> Project(
        MafStep step,
        IReadOnlyList<MafStepInput> inputs,
        ExecutionSnapshot snapshot,
        IReadOnlyList<MafStepOutput> outputs);
}