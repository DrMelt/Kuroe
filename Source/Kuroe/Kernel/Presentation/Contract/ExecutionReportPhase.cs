namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>执行器报告给出的执行阶段，供展示与检查使用。</summary>
public enum ExecutionReportPhase
{
    /// <summary>执行器已建立，尚未开始工作。</summary>
    Started,

    /// <summary>执行器正常完成。</summary>
    Succeeded,

    /// <summary>执行器给出失败结果或抛出异常。</summary>
    Failed,

    /// <summary>执行被中断。</summary>
    Interrupted,
}