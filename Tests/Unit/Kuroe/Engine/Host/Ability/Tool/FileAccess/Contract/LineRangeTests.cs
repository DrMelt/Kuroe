using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.Tests;

/// <summary>行号范围的解析：缺省取给定量，非正行号与倒置范围拒绝。</summary>
public sealed class LineRangeTests
{
    [Fact(DisplayName = "缺少结束行时保持开放")]
    public void MissingToLeavesTheEndOpen()
    {
        LineRange range = Ok(LineRange.Resolve(null, null, 1, null));

        Assert.Equal(new LineRange(1, null), range);
    }

    [Fact(DisplayName = "行范围显式值覆盖默认值")]
    public void ExplicitValuesOverrideTheDefaults()
    {
        LineRange range = Ok(LineRange.Resolve(3, 9, 1, 200));

        Assert.Equal(new LineRange(3, 9), range);
    }

    [Theory(DisplayName = "非法的起止行号被拒绝并给出非法说明")]
    [InlineData(0, null, "参数 from 要从 1 起，收到 0", Label = "起始行为零")]
    [InlineData(-1, null, "参数 from 要从 1 起，收到 -1", Label = "起始行为负")]
    [InlineData(null, 0, "参数 to 要从 1 起，收到 0", Label = "结束行为零")]
    [InlineData(null, -1, "参数 to 要从 1 起，收到 -1", Label = "结束行为负")]
    public void InvalidBoundIsRejected(int? from, int? to, string expected)
    {
        ErrorOr<LineRange> range = LineRange.Resolve(from, to, 1, 200);

        range.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains(expected, range.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "反向范围被拒绝")]
    public void ReversedRangeIsRejected()
    {
        ErrorOr<LineRange> range = LineRange.Resolve(9, 3, 1, 200);

        range.AssertErrorCode(ToolErrorCodes.Argument);
        Assert.Contains("不能小于", range.FirstError.Description, StringComparison.Ordinal);
    }

    private static LineRange Ok(ErrorOr<LineRange> range)
    {
        Assert.False(range.IsError);

        return range.Value;
    }
}
