using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Kernel.Execution.Contract.Report;

/// <summary>执行器的报告持有：由执行器在本地维护当前报告，初始为未记录。
/// 报告按引用交换，读取不加锁，执行期间与收口后都可读。</summary>
/// <param name="executor">持有报告的执行器身份。</param>
public sealed class ExecutionReportSource(ExecutorIdentity executor) : IExecutionReportSource
{
    private readonly ExecutorIdentity _executor = executor;
    private ExecutionReport _report = ExecutionReport.NotRecorded(executor);

    /// <inheritdoc/>
    public ExecutionReport Report => Volatile.Read(ref _report);

    /// <inheritdoc/>
    public event Action? ReportChanged;

    /// <summary>换成新的报告，与当前报告不同时通知。报告的执行器身份必须与本来源一致。</summary>
    public void Publish(ExecutionReport report)
    {
        if (report.Executor != _executor)
        {
            throw new InvalidOperationException(
                $"报告的执行器 {report.Executor} 与 {_executor} 不一致。");
        }

        ExecutionReport previous = Interlocked.Exchange(ref _report, report);

        if (!Equals(previous, report))
        {
            ReportChanged?.Invoke();
        }
    }
}