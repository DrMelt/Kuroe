using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.Tests;

/// <summary>文本替换条件：缺参数、空 pattern、区分大小写时的相同文本与原文换行保留。</summary>
public sealed class TextReplacementTests
{
    [Fact(DisplayName = "创建拒绝缺少替换文本")]
    public void CreateRejectsMissingReplacement()
    {
        ErrorOr<TextReplacement> result = TextReplacement.Create(Query("old"), null);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Argument, result.FirstError.Code);
        Assert.Contains("replacement", result.FirstError.Description);
    }

    [Fact(DisplayName = "创建拒绝相同文本")]
    public void CreateRejectsIdenticalText()
    {
        ErrorOr<TextReplacement> result = TextReplacement.Create(Query("old"), "old");

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Argument, result.FirstError.Code);
        Assert.Contains("相同", result.FirstError.Description);
    }

    [Fact(DisplayName = "创建接受换行不同的原文文本")]
    public void CreateAcceptsDifferentRawNewlines()
    {
        TextReplacement replacement = Success(TextReplacement.Create(Query("a\r\nb"), "a\nb"));

        Assert.Equal("a\r\nb", replacement.Pattern.Source);
        Assert.Equal("a\nb", replacement.Replacement);
    }

    [Fact(DisplayName = "创建接受空替换")]
    public void CreateAcceptsEmptyReplacement()
    {
        TextReplacement replacement = Success(TextReplacement.Create(Query("old"), string.Empty));

        Assert.Equal(string.Empty, replacement.Replacement);
    }

    [Fact(DisplayName = "创建保留模式与替换文本的原文换行")]
    public void CreateKeepsRawPatternAndReplacementNewlines()
    {
        TextReplacement replacement = Success(TextReplacement.Create(Query("a\r\nb\rc"), "x\r\ny\nz"));

        Assert.Equal("a\r\nb\rc", replacement.Pattern.Source);
        Assert.Equal("x\r\ny\nz", replacement.Replacement);
    }

    [Fact(DisplayName = "正则匹配相同文本时创建仍接受")]
    public void CreateAcceptsIdenticalTextForARegex()
    {
        TextReplacement replacement = Success(TextReplacement.Create(Query("a+", regex: true), "a+"));

        Assert.Equal("a+", replacement.Replacement);
    }

    [Fact(DisplayName = "创建接受空白模式")]
    public void CreateAcceptsAWhitespacePattern()
    {
        TextReplacement literal = Success(TextReplacement.Create(Query(" "), "x"));
        TextReplacement regex = Success(TextReplacement.Create(Query(" ", regex: true), "x"));

        Assert.Equal(" ", literal.Pattern.Source);
        Assert.Equal(" ", regex.Pattern.Source);
    }

    [Fact(DisplayName = "创建接受模板中的未知分组引用")]
    public void CreateAcceptsAnUnknownGroupReferenceInTheTemplate()
    {
        TextReplacement replacement =
            Success(TextReplacement.Create(Query("(?<word>[a-z]+)", regex: true), "${nope}"));

        Assert.Equal("${nope}", replacement.Replacement);
    }

    private static TextQuery Query(string pattern, bool regex = false)
    {
        ErrorOr<TextQuery> query = TextQuery.Create(pattern, regex);
        Assert.False(query.IsError);

        return query.Value;
    }

    private static TextReplacement Success(ErrorOr<TextReplacement> result)
    {
        Assert.False(result.IsError);

        return result.Value;
    }
}