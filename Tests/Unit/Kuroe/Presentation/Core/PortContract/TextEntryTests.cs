using Kuroe.Presentation.Contract;
using Xunit;

namespace Kuroe.Presentation.Tests.PortContract;

/// <summary>输入取值规则：单行与凭据去掉前后空白，空内容视为取消。</summary>
public sealed class TextEntryTests
{
    [Fact(DisplayName = "取消时没有取值")]
    public void CancellationHasNoValue()
    {
        Assert.Null(TextEntry.Accepted(null));
        Assert.Null(TextEntry.Accepted(string.Empty));
        Assert.Null(TextEntry.Accepted("   "));
    }

    [Fact(DisplayName = "取值去掉前后空白")]
    public void ValueIsTrimmed()
    {
        Assert.Equal("目标", TextEntry.Accepted("  目标 "));
    }
}
