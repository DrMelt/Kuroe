using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>文件或目录名称的匹配模式：只支持 * 与 ?，按序数比较，所有平台都区分大小写。</summary>
public sealed class NamePattern
{
    private NamePattern(string value) => Value = value;

    /// <summary>归一后的模式文本。</summary>
    public string Value { get; }

    /// <summary>从条目建立名称模式。空条目、路径分隔符与 . 或 .. 拒绝。</summary>
    /// <param name="pattern">名称模式文本。</param>
    public static ErrorOr<NamePattern> Create(string? pattern)
    {
        string value = pattern?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            return ToolErrors.Argument("名称模式不能为空。");
        }

        if (value.Contains('/') || value.Contains('\\'))
        {
            return ToolErrors.Argument($"名称模式 {pattern} 不能包含路径分隔符。");
        }

        if (value is "." or "..")
        {
            return ToolErrors.Argument($"名称模式 {pattern} 不能是 . 或 ..。");
        }

        return new NamePattern(value);
    }

    /// <summary>名称是否匹配。* 匹配零个或多个字符，? 匹配一个字符，其余字符按序数比较。</summary>
    /// <param name="name">文件或目录名称。</param>
    public bool Matches(string name)
    {
        int patternIndex = 0;
        int nameIndex = 0;
        int starIndex = -1;
        int starNameIndex = 0;

        while (nameIndex < name.Length)
        {
            if (patternIndex < Value.Length
                && (Value[patternIndex] == '?' || Value[patternIndex] == name[nameIndex]))
            {
                patternIndex++;
                nameIndex++;
            }
            else if (patternIndex < Value.Length && Value[patternIndex] == '*')
            {
                starIndex = patternIndex++;
                starNameIndex = nameIndex;
            }
            else if (starIndex >= 0)
            {
                patternIndex = starIndex + 1;
                nameIndex = ++starNameIndex;
            }
            else
            {
                return false;
            }
        }

        while (patternIndex < Value.Length && Value[patternIndex] == '*')
        {
            patternIndex++;
        }

        return patternIndex == Value.Length;
    }

    /// <summary>模式文本。</summary>
    public override string ToString() => Value;
}
