using ErrorOr;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Shared.Tests;

/// <summary>行号范围的解析：缺省取给定量，非法数字与倒置范围拒绝。</summary>
public sealed class LineRangeTests
{
    [Fact(DisplayName = "缺少结束行时保持开放")]
    public void Missing_to_leaves_the_end_open()
    {
        LineRange range = Ok(LineRange.Parse(null, null, 1, null));

        Assert.Equal(new LineRange(1, null), range);
    }

    [Fact(DisplayName = "行范围显式值覆盖默认值")]
    public void Explicit_values_override_the_defaults()
    {
        LineRange range = Ok(LineRange.Parse("3", "9", 1, 200));

        Assert.Equal(new LineRange(3, 9), range);
    }

    [Theory]
    [InlineData("x", null, "要写成数字", Label = "起始行非数字")]
    [InlineData("0", null, "起始行号", Label = "起始行为零")]
    [InlineData(null, "x", "要写成数字", Label = "结束行非数字")]
    [InlineData(null, "0", "结束行号", Label = "结束行为零")]
    public void Invalid_number_is_rejected(string? from, string? to, string expected)
    {
        ErrorOr<LineRange> range = LineRange.Parse(from, to, 1, 200);

        Assert.True(range.IsError);
        Assert.Contains(expected, range.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "反向范围被拒绝")]
    public void Reversed_range_is_rejected()
    {
        ErrorOr<LineRange> range = LineRange.Parse("9", "3", 1, 200);

        Assert.True(range.IsError);
        Assert.Contains("不能小于", range.FirstError.Description, StringComparison.Ordinal);
    }

    private static LineRange Ok(ErrorOr<LineRange> range)
    {
        Assert.False(range.IsError);

        return range.Value;
    }
}
