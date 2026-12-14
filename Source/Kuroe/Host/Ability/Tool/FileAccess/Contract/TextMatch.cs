namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>文本查找模式命中的原文范围。</summary>
/// <param name="Index">匹配起点，从 0 起。</param>
/// <param name="Length">匹配长度，以 UTF-16 字符计。</param>
public readonly record struct TextMatch(int Index, int Length);
