using Kuroe.Host.Ability.Tool.FileAccess.Shared;

namespace Kuroe.Host.Ability.Tool.FileAccess.Output;

/// <summary>尾部读取的输出：保留最近的完整行，超出字符上限时从最早的行开始省略。</summary>
/// <param name="Read">尾部读取结果。</param>
/// <param name="LineNumbers">是否在每行前输出行号。</param>
/// <param name="MaxCharacters">正文总字符上限。</param>
public readonly record struct TailText(
    SourceLineReadResult Read,
    bool LineNumbers,
    int MaxCharacters)
{
    /// <summary>尾部文本。省略更早的行或截断单行时在正文前写提示。</summary>
    public override string ToString()
    {
        if (Read.Lines.Count == 0)
        {
            return "（已到文件结尾，文件没有内容）";
        }

        int width = LineNumbers ? LineNumberFormat.Width(Read.Lines[^1].Number) : 0;
        int length = Read.Lines.Sum(line => Length(line, width));
        int start = 0;

        while (length > MaxCharacters && start < Read.Lines.Count - 1)
        {
            length -= Length(Read.Lines[start], width);
            start++;
        }

        IReadOnlyList<SourceLine> lines = [.. Read.Lines.Skip(start)];
        LimitedText limited = new(new SourceLineText(lines, LineNumbers).ToString(), MaxCharacters);
        string content = new MarkedText(limited.Body).ToString();

        if (limited.Truncated)
        {
            string notice = start > 0
                ? $"（内容超过 {MaxCharacters} 字符，已省略更早的 {start} 行并截断）"
                : $"（内容超过 {MaxCharacters} 字符，已截断）";
            return new NoticeText(notice, content).ToString();
        }

        if (start > 0)
        {
            return new NoticeText(
                $"（内容超过 {MaxCharacters} 字符，已省略更早的 {start} 行）",
                content).ToString();
        }

        int first = lines[0].Number;
        int last = lines[^1].Number;
        string range = first == last ? $"第 {first} 行" : $"第 {first} 到 {last} 行";
        return new NoticeText($"（已到文件结尾，实际返回{range}）", content).ToString();
    }

    /// <summary>一行渲染后的长度，行号宽度按最大行号固定。</summary>
    private static int Length(SourceLine line, int width) =>
        (width > 0 ? width + 2 : 0)
        + SourceLineText.DisplayText(line).Length
        + (line.Terminator?.Value.Length ?? 0);
}