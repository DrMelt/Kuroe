using Kuroe.Console.Views;
using Xunit;

namespace Kuroe.Console.Tests.Views;

/// <summary>自行处理按键的视图必须可获焦点，否则按键落到底层对话框，菜单选择与多行输入都取不到内容。</summary>
public sealed class InteractiveViewFocusTests
{
    [Fact(DisplayName = "菜单列表可获焦点")]
    public void Menu_list_can_focus()
    {
        MenuListView<string> list = new(["甲", "乙"], label => label);

        Assert.True(list.CanFocus);
    }

    [Fact(DisplayName = "多行编辑区可获焦点")]
    public void Multiline_editor_can_focus()
    {
        MultilineEditor editor = new();

        Assert.True(editor.CanFocus);
    }
}