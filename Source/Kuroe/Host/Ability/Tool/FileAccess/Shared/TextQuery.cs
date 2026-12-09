using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;

namespace Kuroe.Host.Ability.Tool.FileAccess.Shared;

/// <summary>文本查找条件：模式文本与模式种类。</summary>
public sealed record TextQuery
{
    private TextQuery(string pattern, bool regex)
    {
        Pattern = pattern;
        IsRegex = regex;
    }

    /// <summary>模式文本，正则模式下按原文解释。</summary>
    public string Pattern { get; }

    /// <summary>pattern 是否按正则解释。</summary>
    public bool IsRegex { get; }

    /// <summary>从工具实参建立查找条件。空文本拒绝。</summary>
    /// <param name="pattern">要查找的文本。</param>
    /// <param name="regex">pattern 是否按正则解释。</param>
    public static ErrorOr<TextQuery> Create(string? pattern, bool regex = false) =>
        string.IsNullOrEmpty(pattern)
            ? ToolErrors.Argument("缺少参数 pattern 或 pattern 为空。")
            : new TextQuery(pattern, regex);

    /// <summary>按条件中的模式文本建立查找模式。</summary>
    public ErrorOr<ITextPattern> CreatePattern() => TextPatternFactory.Create(IsRegex, Pattern);

    /// <summary>按条件中的模式种类为另一份模式文本建立查找模式。</summary>
    /// <param name="source">模式文本。</param>
    public ErrorOr<ITextPattern> CreatePattern(string source) =>
        TextPatternFactory.Create(IsRegex, source);
}
