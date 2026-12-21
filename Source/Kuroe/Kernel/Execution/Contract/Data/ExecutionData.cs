namespace Kuroe.Kernel.Execution.Contract.Data;

/// <summary>一次执行附带的三部分数据：执行器自定义数据、恢复数据与执行器报告。
/// 三部分共用同一载荷形状，格式由执行实现解释，内核只保存与转交，不解释负载。</summary>
public sealed record ExecutionData(
    ExecutionPayload? Custom = null,
    ExecutionPayload? Restore = null,
    ExecutionPayload? Report = null)
{
    /// <summary>尚未记录报告的格式名。执行器未给出报告，或重建的存档没有报告时使用，负载为空。</summary>
    public const string NotRecordedReportFormat = "execution.report.not-recorded.v1";

    /// <summary>尚未记录报告的载荷。</summary>
    public static ExecutionPayload NotRecordedReport => new(NotRecordedReportFormat, string.Empty);

    /// <summary>三部分都没有给出。</summary>
    public static ExecutionData Empty { get; } = new();

    /// <summary>只带未记录报告的初始执行数据。</summary>
    public static ExecutionData Initial { get; } = new(Report: NotRecordedReport);

    /// <summary>是否留有恢复数据。</summary>
    public bool HasRestore => Restore is not null;

    /// <summary>报告是否由执行器给出并记录了负载。</summary>
    public bool IsReportRecorded => Report is { } report && report.Format != NotRecordedReportFormat;

    /// <summary>补上缺失的未记录报告，使执行数据始终带报告。</summary>
    public ExecutionData Normalize() =>
        Report is null ? this with { Report = NotRecordedReport } : this;
}
