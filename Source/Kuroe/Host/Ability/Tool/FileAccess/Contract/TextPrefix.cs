namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>文本前缀截取：按 UTF-16 码元计数，不切开代理对。</summary>
public static class TextPrefix
{
    /// <summary>取前 limit 个字符。末尾是高代理项时丢弃该代理项。</summary>
    /// <param name="text">原文。</param>
    /// <param name="limit">字符上限。</param>
    public static string Take(string text, int limit)
    {
        if (limit <= 0)
        {
            return string.Empty;
        }

        if (text.Length <= limit)
        {
            return text;
        }

        int length = limit;
        if (char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }

        return text[..length];
    }
}
