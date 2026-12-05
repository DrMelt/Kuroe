using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Console.Views;
using Terminal.Gui.Views;
using Xunit;

#pragma warning disable CS0618 // 只读长文本仍用标准 TextView，EditorView 尚未接入。

namespace Kuroe.Console.Tests.Views;

/// <summary>视图选择：由块组成决定，纯只读文本块交标准文本视图，表格块交标准表格视图，
/// 树块交标准树视图，字段块与清单条目块交可聚焦的条目视图。</summary>
public sealed class PageBodyHostTests
{
    [Fact(DisplayName = "只读文本块交标准文本视图")]
    public void Text_blocks_go_to_the_text_view()
    {
        PageBodyHost host = new();

        host.Show(new PageTextBlock([new ContentLine("只读", Tone.Normal)]));

        Assert.IsType<TextView>(host.CurrentView);
    }

    [Fact(DisplayName = "表格块交标准表格视图")]
    public void Table_blocks_go_to_the_table_view()
    {
        PageBodyHost host = new();

        host.Show(new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])])));

        Assert.IsType<TableView>(host.CurrentView);
    }

    [Fact(DisplayName = "树块交标准树视图")]
    public void Tree_blocks_go_to_the_tree_view()
    {
        PageBodyHost host = new();

        host.Show(new PageTreeBlock(new PageTree([new PageTreeNode("根", [])])));

        Assert.IsType<TreeView>(host.CurrentView);
    }

    [Fact(DisplayName = "字段块与清单条目块交可聚焦的条目视图")]
    public void Field_and_entry_blocks_go_to_the_entries_view()
    {
        PageBodyHost host = new();

        host.Show(new PageFieldBlock([new PageField("标签", "取值", Tone.Normal)]));
        PageBodyView fields = Assert.IsType<PageBodyView>(host.CurrentView);
        Assert.True(fields.CanFocus);

        host.Show(new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)]));

        Assert.IsType<PageBodyView>(host.CurrentView);
        Assert.True(host.CurrentView.CanFocus);
    }

    [Fact(DisplayName = "块按块序逐块换承载视图，视图选择只由块组成决定")]
    public void The_view_follows_the_block_order()
    {
        PageBodyHost host = new();
        IPageBlock[] blocks =
        [
            new PageFieldBlock([new PageField("标签", "取值", Tone.Normal)]),
            new PageEntryBlock([PageEntry.Plain("甲", Tone.Normal)], "区块"),
            new PageTableBlock(new PageTable(["列"], [new PageTableRow(["值"])])),
            new PageTreeBlock(new PageTree([new PageTreeNode("根", [])])),
            new PageTextBlock([new ContentLine("只读", Tone.Normal)]),
        ];
        Type[] expected =
        [
            typeof(PageBodyView),
            typeof(PageBodyView),
            typeof(TableView),
            typeof(TreeView),
            typeof(TextView),
        ];

        for (int index = 0; index < blocks.Length; index++)
        {
            host.Show(blocks[index]);
            Assert.Equal(expected[index], host.CurrentView.GetType());
        }
    }
}