using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Kernel.Execution.Contract.Tests;

/// <summary>无法完成上报的值对象：原因非空、去首尾空白，按原因相等。</summary>
public sealed class CannotCompleteReportTests
{
    [Fact(DisplayName = "按原因建立上报并去掉首尾空白")]
    public void CreateTrimsTheReason()
    {
        CannotCompleteReport report = CannotCompleteReport.Create("  缺少资料  ").Value;

        Assert.Equal("缺少资料", report.Reason);
        Assert.Equal("缺少资料", report.ToString());
    }

    [Theory(DisplayName = "建立拒绝空白原因")]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateRejectsABlankReason(string reason)
    {
        ErrorOr<CannotCompleteReport> created = CannotCompleteReport.Create(reason);

        created.AssertErrorCode(ExecutionErrorCodes.Contract);
        created.AssertErrorShownContains("无法完成原因不能为空白。");
    }

    [Fact(DisplayName = "构造拒绝空白原因")]
    public void ConstructorRejectsABlankReason() =>
        Assert.Throws<ArgumentException>(() => new CannotCompleteReport("   "));

    [Fact(DisplayName = "原因相同即相等")]
    public void ReportsWithTheSameReasonAreEqual() =>
        Assert.Equal(new CannotCompleteReport("缺少资料"), new CannotCompleteReport(" 缺少资料 "));
}