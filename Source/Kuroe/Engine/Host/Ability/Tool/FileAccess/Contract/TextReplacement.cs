using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>一次文本替换的条件：查找条件、原文模式与 replacement。
/// 字面模式下模式与替换文本相同拒绝，replacement 缺失拒绝。</summary>
public sealed record TextReplacement
{
    private TextReplacement(TextQuery query, ITextPattern pattern, string replacement)
    {
        Query = query;
        Pattern = pattern;
        Replacement = replacement;
    }

    /// <summary>查找条件，提供模式文本与模式种类。</summary>
    public TextQuery Query { get; }

    /// <summary>按原文解释的查找模式。</summary>
    public ITextPattern Pattern { get; }

    /// <summary>原样写入的替换模板，可为空。</summary>
    public string Replacement { get; }

    /// <summary>建立替换条件，pattern 与 replacement 保留原文。
    /// 缺 replacement 或字面模式下两者相同拒绝。</summary>
    /// <param name="query">查找条件。</param>
    /// <param name="replacement">替换模板，可为空。</param>
    public static ErrorOr<TextReplacement> Create(TextQuery query, string? replacement)
    {
        if (replacement is null)
        {
            return ToolErrors.Argument("缺少参数 replacement。");
        }

        if (!query.IsRegex && query.Pattern == replacement)
        {
            return ToolErrors.Argument("pattern 与 replacement 相同，替换不会改变文件。");
        }

        ErrorOr<ITextPattern> pattern = query.CreatePattern();
        if (pattern.IsError)
        {
            return pattern.ErrorsOrEmptyList;
        }

        return new TextReplacement(query, pattern.Value, replacement);
    }
}
