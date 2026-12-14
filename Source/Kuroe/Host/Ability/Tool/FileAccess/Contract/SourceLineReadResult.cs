namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>按行号范围读取文件的结果。</summary>
/// <param name="Lines">读取到的行，行号连续。空文件为一行空行，起始行超出文件长度时没有行。</param>
/// <param name="ToBeyondEnd">请求的结束行超出文件尾。字符预算先触发时为假。</param>
/// <param name="Truncated">字符预算导致内容被截断或省略。</param>
/// <param name="EndLine">文本覆盖到的最后一行，截断时可能只有前缀。起始行超出文件长度时为空。</param>
public readonly record struct SourceLineReadResult(
    IReadOnlyList<SourceLine> Lines,
    bool ToBeyondEnd,
    bool Truncated = false,
    int? EndLine = null)
{
    /// <summary>各行内容与终止符按顺序拼成的文本。</summary>
    public string Text =>
        string.Concat(Lines.Select(line => line.Text + (line.Terminator?.Value ?? string.Empty)));

    /// <summary>文本的第一行行号。没有行时为 1。</summary>
    public int FirstLine => Lines.Count > 0 ? Lines[0].Number : 1;

    /// <summary>文本的最后一行行号。没有结束行时为第一行行号。</summary>
    public int LastLine => EndLine ?? FirstLine;
}