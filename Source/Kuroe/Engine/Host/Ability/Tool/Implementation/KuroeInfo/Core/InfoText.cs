using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>信息查询工具共用的时间与执行器摘要展示文本。</summary>
internal static class InfoText
{
    /// <summary>耗时的展示名。</summary>
    public static string Elapsed(TimeSpan span) => span.TotalMinutes < 1
        ? $"{span.TotalSeconds:0}秒"
        : $"{(int)span.TotalMinutes}分{span.Seconds:00}秒";

    /// <summary>时刻的展示名，未发生时用占位。</summary>
    public static string Clock(DateTimeOffset? at) => at is null ? "—" : at.Value.ToLocalTime().ToString("HH:mm:ss");

    /// <summary>执行请求次数的展示名，未返回用量的请求数附在次数后。</summary>
    public static string Requests(ExecutionReportValue.Requests requests) => requests.WithoutUsage switch
    {
        0 => $"{requests.Total} 次",
        var missing when missing == requests.Total => $"{requests.Total} 次（均未返回用量）",
        var missing => $"{requests.Total} 次（{missing} 次未返回用量）",
    };

    /// <summary>token 用量的展示条目：输入、输出与合计。缓存输入并入输入，推理并入输出。</summary>
    public static IReadOnlyList<(string Label, string Value)> TokenEntries(ExecutionReportValue.Tokens tokens)
    {
        if (tokens.Input is null && tokens.Output is null && tokens.Total is null)
        {
            return [("用量", "未提供")];
        }

        long? inputShare = InputShare(tokens);
        string input = $"{Count(tokens.Input)}{Percent(inputShare)}";
        if (tokens.CachedInput is { } cached)
        {
            input = $"{input}，缓存输入 {cached:N0}{ShareOf(cached, tokens.Input, "输入")}";
        }

        string output = $"{Count(tokens.Output)}{Percent(inputShare is { } share ? 100 - share : (long?)null)}";
        if (tokens.Reasoning is { } reasoning)
        {
            output = $"{output}，推理 {reasoning:N0}{ShareOf(reasoning, tokens.Output, "输出")}";
        }

        return
        [
            ("输入", input),
            ("输出", output),
            ("合计", Count(tokens.Total)),
        ];
    }

    /// <summary>最近一次请求的上下文 token 数，没有取得时用占位。</summary>
    public static string Context(ExecutionReportValue.Context context) =>
        context.Value is { } tokens ? tokens.ToString("N0") : "未提供";

    /// <summary>通用报告字段取值的展示文本。</summary>
    public static string Value(ExecutionReportValue value) => value switch
    {
        ExecutionReportValue.Text text => text.Value is { Length: > 0 } content ? content : "—",
        ExecutionReportValue.Flag flag => flag.Value ? "是" : "否",
        ExecutionReportValue.Count count => Count(count.Value),
        ExecutionReportValue.Elapsed elapsed => elapsed.Value is { } span ? Elapsed(span) : "—",
        ExecutionReportValue.Requests requests => Requests(requests),
        ExecutionReportValue.Tokens tokens => string.Join('，', TokenEntries(tokens).Select(entry => $"{entry.Label} {entry.Value}")),
        ExecutionReportValue.Context context => Context(context),
        ExecutionReportValue.Texts texts => texts.Values.Count > 0 ? string.Join(' ', texts.Values) : "—",
        _ => "—",
    };

    private static long? InputShare(ExecutionReportValue.Tokens tokens) =>
        tokens.Input is { } input && tokens.Output is { } output && input + output > 0
            ? (long)Math.Round(input * 100d / (input + output), MidpointRounding.AwayFromZero)
            : null;

    private static string ShareOf(long part, long? whole, string name) =>
        whole is { } total && total > 0 && part >= 0 && part <= total
            ? $"（占{name} {(long)Math.Round(part * 100d / total, MidpointRounding.AwayFromZero)}%）"
            : string.Empty;

    private static string Percent(long? share) => share is { } value ? $"（{value}%）" : string.Empty;

    private static string Count(long? value) => value?.ToString("N0") ?? "—";
}
