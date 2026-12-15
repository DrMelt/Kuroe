using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.Tests;

/// <summary>行号范围的解析：缺省取给定量，非法数字与倒置范围拒绝。</summary>
public sealed class LineRangeTests
{
    [Fact(DisplayName = "缺少结束行时保持开放")]
    public void MissingToLeavesTheEndOpen()
    {
        LineRange range = Ok(LineRange.Parse(null, null, 1, null));

        Assert.Equal(new LineRange(1, null), range);
    }

    [Fact(DisplayName = "行范围显式值覆盖默认值")]
    public void ExplicitValuesOverrideTheDefaults()
    {
        LineRange range = Ok(LineRange.Parse("3", "9", 1, 200));

        Assert.Equal(new LineRange(3, 9), range);
    }

    [Theory]
    [InlineData("x", null, "要写成数字", Label = "起始行非数字")]
    [InlineData("0", null, "起始行号", Label = "起始行为零")]
    [InlineData(null, "x", "要写成数字", Label = "结束行非数字")]
    [InlineData(null, "0", "结束行号", Label = "结束行为零")]
    public void InvalidNumberIsRejected(string? from, string? to, string expected)
    {
        ErrorOr<LineRange> range = LineRange.Parse(from, to, 1, 200);

        Assert.True(range.IsError);
        Assert.Equal(ToolErrorCodes.Argument, range.FirstError.Code);
        Assert.Contains(expected, range.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "反向范围被拒绝")]
    public void ReversedRangeIsRejected()
    {
        ErrorOr<LineRange> range = LineRange.Parse("9", "3", 1, 200);

        Assert.True(range.IsError);
        Assert.Equal(ToolErrorCodes.Argument, range.FirstError.Code);
        Assert.Contains("不能小于", range.FirstError.Description, StringComparison.Ordinal);
    }

    private static LineRange Ok(ErrorOr<LineRange> range)
    {
        Assert.False(range.IsError);

        return range.Value;
    }
}
