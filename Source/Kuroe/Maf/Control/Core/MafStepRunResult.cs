namespace Kuroe.Maf.Control;

/// <summary>一次步骤运行的结果：成功产出、失败原因或中断。预期失败与中断不是异常。</summary>
internal sealed record MafStepRunResult(
    MafStepMessage? Message,
    string? FailureReason,
    bool WasInterrupted)
{
    /// <summary>本次运行成功并给出产出。</summary>
    internal static MafStepRunResult Completed(MafStepMessage message) =>
        new(message, null, false);

    /// <summary>本次运行失败。</summary>
    internal static MafStepRunResult Failed(string reason) =>
        new(null, reason, false);

    /// <summary>本次运行被中断，没有产出。</summary>
    internal static MafStepRunResult Interrupted() =>
        new(null, null, true);
}