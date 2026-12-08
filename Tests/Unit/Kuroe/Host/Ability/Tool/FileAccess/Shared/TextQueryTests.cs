using ErrorOr;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Shared.Tests;

/// <summary>文本查找条件：空模式拒绝，字面与正则模式的建立。</summary>
public sealed class TextQueryTests
{
    [Fact(DisplayName = "创建拒绝空模式")]
    public void Create_rejects_an_empty_pattern()
    {
        Assert.True(TextQuery.Create(string.Empty).IsError);
        Assert.True(TextQuery.Create(null).IsError);
    }

    [Fact(DisplayName = "创建模式默认使用字面模式")]
    public void CreatePattern_uses_a_literal_pattern_by_default()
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
    public void CreatePattern_uses_a_regex_pattern_when_requested()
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
    public void CreatePattern_accepts_a_whitespace_pattern()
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
    public void CreatePattern_rejects_an_invalid_regex()
    {
        ErrorOr<TextQuery> query = TextQuery.Create("(", regex: true);
        Assert.False(query.IsError);

        ErrorOr<ITextPattern> pattern = query.Value.CreatePattern();

        Assert.True(pattern.IsError);
        Assert.Contains("pattern", pattern.FirstError.Description);
    }
}