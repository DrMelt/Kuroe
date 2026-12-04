namespace Kuroe.ConsoleTui.Presentation;

/// <summary>裁剪与截断标注的唯一来源：各处共用同一批长度上限与同一种标注文案。</summary>
internal static class Truncation
{
    /// <summary>列表里标题一行能看到的字符数。</summary>
    public const int TitleLimit = 30;

    /// <summary>等待提问一行能看到的字符数。</summary>
    public const int QuestionLimit = 40;

    /// <summary>阻塞原因一行能看到的字符数。</summary>
    public const int BlockLimit = 80;

    /// <summary>输入取值一行能看到的字符数。</summary>
    public const int ValueLimit = 70;

    /// <summary>契约端口说明一行能看到的字符数。</summary>
    public const int PortLimit = 60;

    /// <summary>一条会话消息一行能看到的字符数。</summary>
    public const int MessageLimit = 200;

    /// <summary>截断后的标注，写在被截断的文本之后。</summary>
    public const string Mark = "（已截断）";

    /// <summary>把多行文本压成一行，超过长度时截取前缀并给出是否截断；截断不追加记号。</summary>
    /// <param name="text">原文，可能含换行。</param>
    /// <param name="limit">保留的字符数。</param>
    public static (string Text, bool Truncated) Cut(string text, int limit)
    {
        string flat = text.Replace('\n', ' ').Replace('\r', ' ').Trim();

        return flat.Length <= limit ? (flat, false) : (flat[..limit], true);
    }

    /// <summary>把多行文本压成一行，被截断时在末尾标注。</summary>
    /// <param name="text">原文，可能含换行。</param>
    /// <param name="limit">保留的字符数。</param>
    public static string Marked(string text, int limit)
    {
        (string flat, bool truncated) = Cut(text, limit);

        return truncated ? $"{flat}{Mark}" : flat;
    }
}