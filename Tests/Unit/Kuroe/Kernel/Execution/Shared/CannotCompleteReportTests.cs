using ErrorOr;
using Xunit;
using Kuroe.Kernel.Execution.Shared.Contract;

namespace Kuroe.Kernel.Execution.Shared.Tests;

/// <summary>无法完成上报的值对象：原因非空、去首尾空白，按原因相等。</summary>
public sealed class CannotCompleteReportTests
{
    [Fact(DisplayName = "按原因建立上报并去掉首尾空白")]
    public void Create_trims_the_reason()
    {
        CannotCompleteReport report = CannotCompleteReport.Create("  缺少资料  ").Value;

        Assert.Equal("缺少资料", report.Reason);
        Assert.Equal("缺少资料", report.ToString());
    }

    [Theory(DisplayName = "建立拒绝空白原因")]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_rejects_a_blank_reason(string reason)
    {
        ErrorOr<CannotCompleteReport> created = CannotCompleteReport.Create(reason);

        Assert.True(created.IsError);
        Assert.Equal("无法完成原因不能为空白。", created.FirstError.Description);
    }

    [Fact(DisplayName = "构造拒绝空白原因")]
    public void Constructor_rejects_a_blank_reason() =>
        Assert.Throws<ArgumentException>(() => new CannotCompleteReport("   "));

    [Fact(DisplayName = "原因相同即相等")]
    public void Reports_with_the_same_reason_are_equal() =>
        Assert.Equal(new CannotCompleteReport("缺少资料"), new CannotCompleteReport(" 缺少资料 "));
}