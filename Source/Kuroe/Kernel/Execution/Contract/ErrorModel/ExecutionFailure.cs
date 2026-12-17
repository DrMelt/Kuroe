using System.Globalization;
using ErrorOr;

namespace Kuroe.Kernel.Execution.Contract.ErrorModel;

/// <summary>一次执行的失败原因：错误码、说明与文本键值元数据。失败原因在收口时保留结构，展示与记录各自渲染。</summary>
public sealed record ExecutionFailure
{
    /// <summary>按错误码、说明与元数据建立失败原因，错误码与说明不能为空白；元数据复制为字典，空键不进入元数据，空值归一为空串。</summary>
    /// <param name="code">错误码，标识错误种类。</param>
    /// <param name="message">错误说明，面向用户或模型。</param>
    /// <param name="metadata">文本键值元数据，没有时为空。</param>
    public ExecutionFailure(string code, string message, IReadOnlyDictionary<string, string>? metadata = null)
    {
        Code = Required(code, "失败错误码", nameof(code));
        Message = Required(message, "失败说明", nameof(message));
        Metadata = Copy(metadata);
    }

    /// <summary>错误码，标识错误种类。</summary>
    public string Code { get; private init; }

    /// <summary>错误说明，面向用户或模型。</summary>
    public string Message { get; private init; }

    /// <summary>文本键值元数据，没有时为空。</summary>
    public IReadOnlyDictionary<string, string>? Metadata { get; private init; }

    private static string Required(string text, string field, string parameter) =>
        string.IsNullOrWhiteSpace(text)
            ? throw new ArgumentException($"{field}不能为空白。", parameter)
            : text;

    private static Dictionary<string, string>? Copy(IReadOnlyDictionary<string, string>? metadata)
    {
        if (metadata is not { Count: > 0 })
        {
            return null;
        }

        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in metadata)
        {
            if (!string.IsNullOrWhiteSpace(pair.Key))
            {
                values[pair.Key] = pair.Value ?? string.Empty;
            }
        }

        return values.Count > 0 ? values : null;
    }
}

/// <summary>执行侧失败原因的构造：错误值、无法完成上报、中断与未收口共用这一处。</summary>
public static class ExecutionFailures
{
    /// <summary>由错误值建立失败原因，保留错误码、说明与元数据；元数据只保留文本与标量，结构化值不进入元数据。</summary>
    public static ExecutionFailure From(Error error) =>
        new(error.Code, error.Description, MetadataOf(error));

    /// <summary>无法完成上报的失败原因，保留上报内容。</summary>
    public static ExecutionFailure CannotComplete(CannotCompleteReport report) =>
        new(ExecutionErrorCodes.CannotComplete, $"模型报告无法完成：{report.Reason}");

    /// <summary>执行被中断的失败原因。</summary>
    public static ExecutionFailure Interrupted(string reason) =>
        new(ExecutionErrorCodes.Interrupted, reason);

    /// <summary>执行未收口的失败原因。</summary>
    public static ExecutionFailure Uncollected(string reason) =>
        new(ExecutionErrorCodes.Uncollected, reason);

    private static Dictionary<string, string>? MetadataOf(Error error)
    {
        if (error.Metadata is not { Count: > 0 } metadata)
        {
            return null;
        }

        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach ((string key, object value) in metadata)
        {
            if (!string.IsNullOrWhiteSpace(key) && TextOf(value) is { } text)
            {
                values[key] = text;
            }
        }

        return values.Count > 0 ? values : null;
    }

    private static string? TextOf(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => null,
    };
}
