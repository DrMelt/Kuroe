using Kuroe.Presentation.Contract;
using Xunit;

namespace Kuroe.Presentation.Tests.Input;

/// <summary>确认：默认停在保留现状项，只有选中确认项才为真，取消保持现状。</summary>
public sealed class ConfirmationTests
{
    [Fact(DisplayName = "默认项是保留现状")]
    public void DefaultChoiceKeepsTheStatusQuo()
    {
        Confirmation confirmation = new("× 确认退出", "← 返回主菜单");

        Assert.Equal("← 返回主菜单", confirmation.Choices[Confirmation.DefaultIndex]);
        Assert.False(Confirmation.Accepted(Confirmation.DefaultIndex, canceled: false));
    }

    [Fact(DisplayName = "选中确认项才为真")]
    public void OnlyTheConfirmChoiceIsAccepted()
    {
        Assert.True(Confirmation.Accepted(1, canceled: false));
    }

    [Fact(DisplayName = "取消保持现状")]
    public void CancellationKeepsTheStatusQuo()
    {
        Assert.False(Confirmation.Accepted(1, canceled: true));
    }
}
