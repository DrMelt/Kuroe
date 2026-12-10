using ErrorOr;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Shared.Tests;

/// <summary>读取上限的解析：缺省值、总上限边界与单行上限。</summary>
public sealed class ReadLimitsTests
{
    [Fact(DisplayName = "缺失值采用默认值")]
    public void Missing_values_take_the_defaults()
    {
        ReadLimits limits = Ok(ReadLimits.Parse(null, null));

        Assert.Equal(
            new ReadLimits(ReadLimits.DefaultCharacters, ReadLimits.DefaultLineCharacters),
            limits);
    }

    [Fact(DisplayName = "读取上限显式值覆盖默认值")]
    public void Explicit_values_override_the_defaults()
    {
        ReadLimits limits = Ok(ReadLimits.Parse("12000", "500"));

        Assert.Equal(new ReadLimits(12000, 500), limits);
    }

    [Fact(DisplayName = "总上限接受最大值")]
    public void Total_limit_accepts_the_maximum()
    {
        ReadLimits limits = Ok(ReadLimits.Parse("50000", null));

        Assert.Equal(ReadLimits.MaximumCharacters, limits.Characters);
    }

    [Fact(DisplayName = "总上限拒绝超过最大值的值")]
    public void Total_limit_rejects_values_above_the_maximum()
    {
        ErrorOr<ReadLimits> limits = ReadLimits.Parse("50001", null);

        Assert.True(limits.IsError);
        Assert.Contains("maxChars", limits.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "行上限没有上界")]
    public void Line_limit_has_no_upper_bound()
    {
        ReadLimits limits = Ok(ReadLimits.Parse(null, "50001"));

        Assert.Equal(50001, limits.LineCharacters);
    }

    [Theory]
    [InlineData("x", null, "要写成数字", Label = "最大字符非数字")]
    [InlineData("0", null, "maxChars", Label = "最大字符为零")]
    [InlineData("50001", null, "maxChars", Label = "最大字符超上限")]
    [InlineData(null, "x", "要写成数字", Label = "单行最大字符非数字")]
    [InlineData(null, "0", "maxLineChars", Label = "单行最大字符为零")]
    [InlineData(null, "-1", "maxLineChars", Label = "单行最大字符为负")]
    public void Invalid_values_are_rejected(string? maxChars, string? maxLineChars, string expected)
    {
        ErrorOr<ReadLimits> limits = ReadLimits.Parse(maxChars, maxLineChars);

        Assert.True(limits.IsError);
        Assert.Contains(expected, limits.FirstError.Description, StringComparison.Ordinal);
    }

    private static ReadLimits Ok(ErrorOr<ReadLimits> limits)
    {
        Assert.False(limits.IsError);

        return limits.Value;
    }
}
