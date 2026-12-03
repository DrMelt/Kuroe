using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;

namespace Kuroe.ConsoleTui;

/// <summary>启动恢复的报错出口：把合并后的恢复报告逐条写到 stderr。恢复失败是否阻断不在这里判定。</summary>
/// <param name="output">stderr 写出端口。</param>
internal sealed class TuiRecovery(TuiOutput output)
{
    /// <summary>逐条报出恢复失败。</summary>
    public void Report(TaskLoadReport report)
    {
        foreach (TaskLoadFailure failure in report.Failures)
        {
            output.Report(failure.Errors);
        }
    }
}