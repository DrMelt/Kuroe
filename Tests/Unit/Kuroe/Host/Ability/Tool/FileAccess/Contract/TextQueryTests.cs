using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.Tests;

/// <summary>文本查找条件：空模式拒绝，字面与正则模式的建立。</summary>
public sealed class TextQueryTests
{
    [Fact(DisplayName = "创建拒绝空模式")]
    public void CreateRejectsAnEmptyPattern()
    {
        TextQuery.Create(string.Empty).AssertErrorCode(ToolErrorCodes.Argument);
        TextQuery.Create(null).AssertErrorCode(ToolErrorCodes.Argument);
    }

    [Fact(DisplayName = "创建模式默认使用字面模式")]
    public void CreatePatternUsesALiteralPatternByDefault()
    {
        ErrorOr<TextQuery> query = TextQuery.Create("a.c");
        Assert.False(query.IsError);

        ErrorOr<ITextPattern> pattern = query.Value.CreatePattern();
        Assert.False(pattern.IsError);

        Assert.False(query.Value.IsRegex);
        Assert.IsType<LiteralTextPattern>(pattern.Value);
        Assert.Equal(new TextMatchSummary(-1, 0), pattern.Value.Scan("abc", 10));
    }

    [Fact(DisplayName = "要求时创建模式使用正则")]
    public void CreatePatternUsesARegexPatternWhenRequested()
    {
        ErrorOr<TextQuery> query = TextQuery.Create("^a+$", regex: true);
        Assert.False(query.IsError);

        ErrorOr<ITextPattern> pattern = query.Value.CreatePattern();
        Assert.False(pattern.IsError);

        Assert.True(query.Value.IsRegex);
        Assert.IsType<RegexTextPattern>(pattern.Value);
        Assert.Equal(new TextMatchSummary(0, 1), pattern.Value.Scan("aaa", 10));
    }

    [Fact(DisplayName = "创建模式接受空白模式")]
    public void CreatePatternAcceptsAWhitespacePattern()
    {
        foreach (bool regex in new[] { false, true })
        {
            ErrorOr<TextQuery> query = TextQuery.Create(" ", regex);
            Assert.False(query.IsError);

            ErrorOr<ITextPattern> pattern = query.Value.CreatePattern();
            Assert.False(pattern.IsError);
            Assert.Equal(new TextMatchSummary(1, 1), pattern.Value.Scan("a b", 10));
        }
    }

    [Fact(DisplayName = "创建模式拒绝非法正则")]
    public void CreatePatternRejectsAnInvalidRegex()
    {
        ErrorOr<TextQuery> query = TextQuery.Create("(", regex: true);
        Assert.False(query.IsError);

        ErrorOr<ITextPattern> pattern = query.Value.CreatePattern();

        pattern.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("pattern", pattern.FirstError.Description);
    }
}