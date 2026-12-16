using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.Tests;

/// <summary>名称模式：条目校验、字面匹配、通配匹配与大小写规则。</summary>
public sealed class NamePatternTests
{
    [Fact(DisplayName = "名称模式拒绝非法条目")]
    public void CreateRejectsInvalidEntries()
    {
        foreach (string? pattern in new[] { null, string.Empty, " ", "a/b", "a\\b", ".", ".." })
        {
            NamePattern.Create(pattern).AssertErrorCode(ToolErrorCodes.Argument);
        }
    }

    [Fact(DisplayName = "名称模式按字面匹配")]
    public void MatchesLiterally()
    {
        NamePattern pattern = Pattern("Makefile");

        Assert.True(pattern.Matches("Makefile"));
        Assert.False(pattern.Matches("makefile"));
        Assert.False(pattern.Matches("Makefile.txt"));
    }

    [Fact(DisplayName = "星号匹配零个或多个字符")]
    public void StarMatchesZeroOrMoreCharacters()
    {
        NamePattern pattern = Pattern("*.cs");

        Assert.True(pattern.Matches(".cs"));
        Assert.True(pattern.Matches("Program.cs"));
        Assert.False(pattern.Matches("Program.CS"));
    }

    [Fact(DisplayName = "问号匹配一个字符")]
    public void QuestionMatchesOneCharacter()
    {
        NamePattern pattern = Pattern("a?.txt");

        Assert.True(pattern.Matches("ab.txt"));
        Assert.False(pattern.Matches("a.txt"));
        Assert.False(pattern.Matches("abc.txt"));
    }

    [Fact(DisplayName = "多个星号按序数匹配")]
    public void MultipleStarsMatchInOrder()
    {
        NamePattern pattern = Pattern("*Tests*.cs");

        Assert.True(pattern.Matches("MyTestsFile.cs"));
        Assert.False(pattern.Matches("MyTestFile.cs"));
    }

    [Fact(DisplayName = "名称匹配区分大小写")]
    public void MatchesIsCaseSensitive()
    {
        NamePattern pattern = Pattern("bin");

        Assert.True(pattern.Matches("bin"));
        Assert.False(pattern.Matches("Bin"));
    }

    private static NamePattern Pattern(string value)
    {
        ErrorOr<NamePattern> pattern = NamePattern.Create(value);
        Assert.False(pattern.IsError);

        return pattern.Value;
    }
}