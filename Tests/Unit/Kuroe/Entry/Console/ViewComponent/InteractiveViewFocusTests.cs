using Kuroe.Console.ViewComponent;
using Xunit;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>自行处理按键的视图必须可获焦点，否则按键落到底层对话框，正文滚动与多行输入都取不到内容。</summary>
public sealed class InteractiveViewFocusTests
{
    [Fact(DisplayName = "页面正文可获焦点")]
    public void PageBodyCanFocus()
    {
        PageBodyView body = new();

        Assert.True(body.CanFocus);
    }

    [Fact(DisplayName = "页面区域允许其子视图获得焦点")]
    public void PageRegionAllowsSubviewsToFocus()
    {
        using PageRegionHost region = new();

        Assert.True(region.CanFocus);
    }
    [Fact(DisplayName = "多行编辑区可获焦点")]
    public void MultilineEditorCanFocus()
    {
        MultilineEditor editor = new();

        Assert.True(editor.CanFocus);
    }
}
