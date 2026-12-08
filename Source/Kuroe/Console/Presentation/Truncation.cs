using System.Globalization;

namespace Kuroe.Console.Presentation;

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

    /// <summary>执行当前活动一行能看到的字符数。</summary>
    public const int ActivityLimit = 40;

    /// <summary>一条会话消息一行能看到的字符数。</summary>
    public const int MessageLimit = 200;

    /// <summary>截断后的标注，写在被截断的文本之后。</summary>
    public const string Mark = "（已截断）";

    /// <summary>把多行文本压成一行，超过长度时截取前缀并给出是否截断；截断不追加记号。
    /// 长度按文本元素计算，不拆开代理对与组合字符。</summary>
    /// <param name="text">原文，可能含换行。</param>
    /// <param name="limit">保留的文本元素数。</param>
    public static (string Text, bool Truncated) Cut(string text, int limit)
    {
        string flat = text.Replace('\n', ' ').Replace('\r', ' ').Trim();
        if (flat.Length == 0 || limit <= 0)
        {
            return (string.Empty, flat.Length > 0);
        }

        TextElementEnumerator elements = StringInfo.GetTextElementEnumerator(flat);
        int kept = 0;
        int end = 0;
        while (elements.MoveNext())
        {
            if (kept == limit)
            {
                return (flat[..end], true);
            }

            kept++;
            end = elements.ElementIndex + ((string)elements.Current).Length;
        }

        return (flat, false);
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