using System.Globalization;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>执行报告的展示名：各执行器表现提供者共用的阶段、是否、取值、计数、耗时与失败说明文本。</summary>
public static class ExecutionReportLabels
{
    /// <summary>执行阶段的展示名。</summary>
    public static string Phase(ExecutionReportPhase phase) => phase switch
    {
        ExecutionReportPhase.Started => "开始",
        ExecutionReportPhase.Succeeded => "成功",
        ExecutionReportPhase.Failed => "失败",
        ExecutionReportPhase.Interrupted => "中断",
        _ => phase.ToString(),
    };

    /// <summary>是否的展示名。</summary>
    public static string Flag(bool value) => value ? "是" : "否";

    /// <summary>报告给出的文本，没有给出时用占位。</summary>
    public static string Text(string? value) => value is { Length: > 0 } ? value : "—";

    /// <summary>报告给出的计数，没有给出时用占位。</summary>
    public static string Count(long? value) => value is { } count
        ? count.ToString("N0", CultureInfo.InvariantCulture)
        : "—";

    /// <summary>报告给出的耗时，尚未结束时用占位。</summary>
    public static string Elapsed(TimeSpan? value) => value is { } span ? InfoLabels.Elapsed(span) : "—";

    /// <summary>报告给出的失败说明表现元素，逐条按逻辑行呈现；没有说明时为空。</summary>
    public static FlowSectionElement? Detail(string? detail) => detail is { Length: > 0 }
        ? new FlowSectionElement.Text(RecordText.Lines(detail)) { Tone = FlowTone.Error }
        : null;
}