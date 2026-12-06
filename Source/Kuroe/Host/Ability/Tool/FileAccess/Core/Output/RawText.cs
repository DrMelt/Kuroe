namespace Kuroe.Host.Ability.Tool.FileAccess.Output;

/// <summary>按原文读取的输出：正文、截断与文本标记。</summary>
/// <param name="Text">读取到的原文，可能比字符上限多一个字符。</param>
/// <param name="MaxCharacters">正文字符上限。</param>
public readonly record struct RawText(string Text, int MaxCharacters)
{
    /// <summary>原文文本。空文件只返回提示，超过上限时在正文前写截断提示。</summary>
    public override string ToString()
    {
        if (Text.Length == 0)
        {
            return "（已到文件结尾，文件没有内容）";
        }

        LimitedText limited = new(Text, MaxCharacters);
        string content = new MarkedText(limited.Body).ToString();

        return limited.Truncated
            ? new NoticeText(limited.Notice, content).ToString()
            : content;
    }
}