namespace Kuroe.Kernel.Execution.Contract.State;

/// <summary>执行状态的终态判定。</summary>
public static class ExecutionStates
{
    /// <summary>不再变化。</summary>
    public static bool IsSettled(this ExecutionState state) =>
        state is ExecutionState.Succeeded or ExecutionState.Failed or ExecutionState.Interrupted;

    /// <summary>还在排队或正在执行。</summary>
    public static bool IsLive(this ExecutionState state) => !state.IsSettled();
}
