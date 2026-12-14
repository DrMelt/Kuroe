using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>文本搜索的一处匹配：文件路径、起止位置与可选匹配内容。</summary>
/// <param name="File">匹配文件的绝对路径。</param>
/// <param name="Line">匹配起始行号，从 1 起。</param>
/// <param name="Offset">匹配起始位置在起始行内的偏移，从 0 起。</param>
/// <param name="EndLine">匹配结束行号，从 1 起。</param>
/// <param name="EndOffset">匹配结束位置在结束行内的偏移，结束位置不包含在匹配内。</param>
/// <param name="Text">匹配内容，保留原文换行，长度不超过 <see cref="DisplayLimit"/>；不返回内容时为 null。</param>
/// <param name="Length">匹配内容的完整字符数；不返回内容时为 null。</param>
/// <param name="Truncated">匹配内容是否被截断；不返回内容时为 null。</param>
public sealed record TextSearchMatch(
    ResolvedPath File,
    int Line,
    int Offset,
    int EndLine,
    int EndOffset,
    string? Text,
    int? Length,
    bool? Truncated)
{
    /// <summary>匹配内容的字符上限，只影响展示，不影响匹配。</summary>
    public const int DisplayLimit = 1000;
}