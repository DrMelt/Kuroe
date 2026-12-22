using ExecutionUsage = Kuroe.Kernel.Execution.Contract.Usage.ExecutionUsage;
using CoreTokenUsage = Kuroe.Kernel.Execution.Contract.Usage.TokenUsage;
using Kuroe.Kernel.Presentation.Contract;

namespace Kuroe.Cli.ViewComponent;

/// <summary>命令行纯文本呈现共用的文本处理与用量展示。</summary>
internal static class PlainText
{
    /// <summary>把 CRLF 与 CR 归一为 LF。</summary>
    public static string Normalize(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>按 LF 切分为逻辑行。</summary>
    public static string[] Lines(string text)
    {
        string[] lines = Normalize(text).Split('\n');
        return lines.Length > 1 && lines[^1].Length == 0 ? lines[..^1] : lines;
    }

    /// <summary>开始端口的一行展示文本。</summary>
    public static string StartPortLabel(FlowStartPortView port)
    {
        string text = port.Name;
        if (port.Value is { Length: > 0 } value)
        {
            text = $"{port.Name}={value}";
        }
        else if (port.Default is { Length: > 0 } defaultValue)
        {
            text = $"{port.Name}，默认 {defaultValue}";
        }

        if (port.HostInput is { Length: > 0 } input)
        {
            text = $"{text}←{input}";
        }

        return port.Constant ? $"{text}·常量" : text;
    }

    /// <summary>执行请求次数的展示名。</summary>
    public static string Requests(ExecutionUsage usage) => usage.RequestsWithoutUsage switch
    {
        0 => $"{usage.RequestCount} 次",
        var missing when missing == usage.RequestCount => $"{usage.RequestCount} 次（均未返回用量）",
        var missing => $"{usage.RequestCount} 次（{missing} 次未返回用量）",
    };

    /// <summary>token 用量的展示条目。</summary>
    public static IReadOnlyList<(string Label, string Value)> TokenEntries(ExecutionUsage usage)
    {
        CoreTokenUsage tokens = usage.Tokens;
        if (!tokens.Known)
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

    /// <summary>最近一次请求的上下文 token 数。</summary>
    public static string Context(ExecutionUsage usage) => usage.ContextTokens is { } tokens
        ? tokens.ToString("N0")
        : "未提供";

    private static long? InputShare(CoreTokenUsage tokens) =>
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
