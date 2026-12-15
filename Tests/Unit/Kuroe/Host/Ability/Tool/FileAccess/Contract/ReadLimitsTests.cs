using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.Tests;

/// <summary>读取上限的解析：缺省值与总上限边界。</summary>
public sealed class ReadLimitsTests
{
    [Fact(DisplayName = "缺失值采用默认值")]
    public void MissingValuesTakeTheDefault()
    {
        ReadLimits limits = Ok(ReadLimits.Parse(null));

        Assert.Equal(new ReadLimits(ReadLimits.DefaultCharacters), limits);
    }

    [Fact(DisplayName = "读取上限显式值覆盖默认值")]
    public void ExplicitValueOverridesTheDefault()
    {
        ReadLimits limits = Ok(ReadLimits.Parse("12000"));

        Assert.Equal(new ReadLimits(12000), limits);
    }

    [Fact(DisplayName = "总上限接受最大值")]
    public void TotalLimitAcceptsTheMaximum()
    {
        ReadLimits limits = Ok(ReadLimits.Parse("50000"));

        Assert.Equal(ReadLimits.MaximumCharacters, limits.Characters);
    }

    [Fact(DisplayName = "总上限拒绝超过最大值的值")]
    public void TotalLimitRejectsValuesAboveTheMaximum()
    {
        ErrorOr<ReadLimits> limits = ReadLimits.Parse("50001");

        Assert.True(limits.IsError);
        Assert.Equal(ToolErrorCodes.Argument, limits.FirstError.Code);
        Assert.Contains("maxChars", limits.FirstError.Description, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("x", "要写成数字", Label = "最大字符非数字")]
    [InlineData("0", "maxChars", Label = "最大字符为零")]
    [InlineData("50001", "maxChars", Label = "最大字符超上限")]
    public void InvalidValuesAreRejected(string? maxChars, string expected)
    {
        ErrorOr<ReadLimits> limits = ReadLimits.Parse(maxChars);

        Assert.True(limits.IsError);
        Assert.Equal(ToolErrorCodes.Argument, limits.FirstError.Code);
        Assert.Contains(expected, limits.FirstError.Description, StringComparison.Ordinal);
    }

    private static ReadLimits Ok(ErrorOr<ReadLimits> limits)
    {
        Assert.False(limits.IsError);

        return limits.Value;
    }
}