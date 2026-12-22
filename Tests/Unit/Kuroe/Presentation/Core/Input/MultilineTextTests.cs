using Kuroe.Presentation.Contract;
using Xunit;

namespace Kuroe.Presentation.Tests.Input;

/// <summary>多行提交规则：提交当前文本，换行归一，末尾换行不计入内容，空内容视为取消。</summary>
public sealed class MultilineTextTests
{
    [Fact(DisplayName = "提交当前文本，末尾换行不计入内容")]
    public void ContentIsSubmittedWithoutTrailingNewlines()
    {
        Assert.Equal("第一行\n第二行", MultilineText.Submitted("第一行\n第二行\n"));
    }

    [Fact(DisplayName = "终止符不再有特殊含义，照常作为内容提交")]
    public void TheOldTerminatorIsOrdinaryContent()
    {
        Assert.Equal("第一行\n;;", MultilineText.Submitted("第一行\n;;"));
    }

    [Fact(DisplayName = "空内容提交返回空以表示取消")]
    public void EmptyContentSubmitsNothing()
    {
        Assert.Null(MultilineText.Submitted(null));
        Assert.Null(MultilineText.Submitted(string.Empty));
        Assert.Null(MultilineText.Submitted("\n\n"));
    }

    [Fact(DisplayName = "换行写法归一为换行符")]
    public void LineEndingsAreNormalized()
    {
        Assert.Equal("第一行\n第二行", MultilineText.Submitted("第一行\r\n第二行\r"));
    }

    [Fact(DisplayName = "初值直接提交即原样交出")]
    public void AnInitialValueIsSubmittedAsIs()
    {
        Assert.Equal("默认目标", MultilineText.Submitted("默认目标"));
    }
}
