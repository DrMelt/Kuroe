using Kuroe.Kernel.Execution.Shared.State;

namespace Kuroe.Maf.Definition;

/// <summary>步骤输出投影：执行收口后把执行产出或输入转发成步骤消息。登记投影时由投影负责产出完整性，空集合表示本次不产生端口产出；未登记投影时直接使用执行契约输出。</summary>
public interface IMafStepOutputProjection
{
    /// <summary>按本次执行与输入给出步骤输出。登记投影的实现负责保证输出端口完整。</summary>
    IReadOnlyList<MafStepOutput> Project(
        MafStep step,
        IReadOnlyList<MafStepInput> inputs,
        ExecutionSnapshot snapshot,
        IReadOnlyList<MafStepOutput> outputs);
}