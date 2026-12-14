namespace Kuroe.Kernel.Execution.Contract.Report;

/// <summary>执行器给出本次执行的报告。报告在建立运行器时即可读取，随执行进展更新，收口时取最后一次。</summary>
public interface IExecutionReportSource
{
    /// <summary>本次执行的当前报告，任何时刻都可读。</summary>
    ExecutionReport Report { get; }

    /// <summary>报告更新后触发。</summary>
    event Action? ReportChanged;
}