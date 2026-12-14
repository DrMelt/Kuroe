using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Kernel.Execution.Contract.Records;

/// <summary>过程记录的严重程度。</summary>
public enum ProcessRecordLevel
{
    /// <summary>一般过程信息。</summary>
    Information,

    /// <summary>可恢复的问题或需要留意的结果。</summary>
    Warning,

    /// <summary>失败或阻塞原因。</summary>
    Error,
}

/// <summary>中性记录格式名。生产方给出具体格式，本层只承载名称。</summary>
public static class ProcessRecordFormats
{
    /// <summary>无法给出具体格式时使用的普通文本格式。</summary>
    public const string Plain = "kuroe.record.plain.v1";
}

/// <summary>过程记录中的一条，按首次出现顺序排列。同执行的连续文本可以合并到较早条目，不同执行的条目各自保留位置。
/// 格式、标签、级别与载荷由写入方给出，取用方不解释格式与载荷。格式、标签与文本在建立时校验，空格式、空标签或空文本直接拒绝，空白文本保留为一条记录。</summary>
public sealed record ProcessRecordEntry
{
    /// <summary>结构化载荷的字符上限。</summary>
    public const int PayloadLimit = 16000;

    /// <summary>建立一条记录。</summary>
    /// <param name="at">发生时刻。</param>
    /// <param name="level">严重程度。</param>
    /// <param name="format">记录格式名，由写入方给出。</param>
    /// <param name="label">条目标签，由写入方给出，取用方不解析。</param>
    /// <param name="text">记录文本。首行为摘要，其余行为详情，至少一行。</param>
    /// <param name="payload">结构化载荷，由写入方编码，取用方不解释。</param>
    /// <param name="execution">条目所属执行。任务级条目为空。</param>
    public ProcessRecordEntry(
        DateTimeOffset at,
        ProcessRecordLevel level,
        string format,
        string label,
        string text,
        string payload = "",
        ExecutionId? execution = null)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            throw new ArgumentException("记录格式不能为空。", nameof(format));
        }

        if (format.Length > 128)
        {
            throw new ArgumentException("记录格式过长。", nameof(format));
        }

        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("记录标签不能为空。", nameof(label));
        }

        if (text.Length == 0)
        {
            throw new ArgumentException("记录文本不能为空。", nameof(text));
        }

        if (payload.Length > PayloadLimit)
        {
            throw new ArgumentException("记录载荷过长。", nameof(payload));
        }

        At = at;
        Level = level;
        Format = format;
        Label = label;
        Text = text;
        Payload = payload;
        Execution = execution;
    }

    /// <summary>建立一条只有普通文本的记录。</summary>
    public ProcessRecordEntry(
        DateTimeOffset at,
        ProcessRecordLevel level,
        string label,
        string text,
        ExecutionId? execution = null)
        : this(at, level, ProcessRecordFormats.Plain, label, text, string.Empty, execution)
    {
    }

    /// <summary>发生时刻。</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>严重程度。</summary>
    public ProcessRecordLevel Level { get; init; }

    /// <summary>记录格式名，由写入方给出，取用方不解释。</summary>
    public string Format { get; init; }

    /// <summary>条目标签，由写入方给出，取用方不解析。</summary>
    public string Label { get; init; }

    /// <summary>记录文本。首行为摘要，其余行为详情，至少一行。</summary>
    public string Text { get; init; }

    /// <summary>结构化载荷，由写入方编码，取用方不解释。</summary>
    public string Payload { get; init; }

    /// <summary>条目所属执行。任务级条目为空。</summary>
    public ExecutionId? Execution { get; init; }
}