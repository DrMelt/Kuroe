using Kuroe.Console.ViewComponent;
using Kuroe.Presentation.Contract;
using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Xunit;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>勾选树对话框：标准树的复选模式承载层级与勾选，初始勾选按模型给出，
/// 空格切换勾选，Enter 或确定按钮确认并交出勾选路径（整棵子树都由工具目录给出的勾满分支交出分支路径，
/// 目录外的分支或含目录外子节点的分支逐项交出子节点），取消与 Esc 返回空结果。</summary>
public sealed class CheckTreeDialogTests
{
    [Fact(DisplayName = "对话框按模型初始化勾选状态，整棵子树勾选沿用分支路径")]
    public void InitialStatesAndBranchResultComeFromTheModel()
    {
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "提示", SampleTree());
        dialog.Layout(new System.Drawing.Size(80, 20));
        TreeView tree = Assert.Single(dialog.SubViews.OfType<TreeView>());

        TreeNode file = (TreeNode)tree.Objects!.First(node => ((TreeNode)node).Text == "file");
        TreeNode read = (TreeNode)file.Children[0];
        TreeNode readFile = (TreeNode)read.Children[0];
        TreeNode write = (TreeNode)file.Children[1];

        Assert.Equal(CheckState.Checked, tree.GetCheckState(read));
        Assert.Equal(CheckState.Checked, tree.GetCheckState(readFile));
        Assert.Equal(CheckState.UnChecked, tree.GetCheckState(write));
        Assert.Equal(CheckState.None, tree.GetCheckState(file));

        Assert.True(tree.NewKeyDownEvent(Key.Enter));

        Assert.Equal(["file/read"], dialog.Result ?? []);
    }

    [Fact(DisplayName = "空格切换勾选，勾满分支后确认交出分支路径")]
    public void SpaceTogglesAndFullBranchEmitsTheBranchPath()
    {
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "提示", SampleTree());
        dialog.Layout(new System.Drawing.Size(80, 20));
        TreeView tree = Assert.Single(dialog.SubViews.OfType<TreeView>());
        TreeNode file = (TreeNode)tree.Objects!.First(node => ((TreeNode)node).Text == "file");
        TreeNode write = (TreeNode)file.Children[1];
        tree.SelectedObject = write;

        tree.NewKeyDownEvent(Key.Space);
        Assert.Equal(CheckState.Checked, tree.GetCheckState(write));

        Assert.Equal(CheckState.Checked, tree.GetCheckState(file));

        Assert.True(tree.NewKeyDownEvent(Key.Enter));

        Assert.Equal(["file"], dialog.Result ?? []);
    }

    [Fact(DisplayName = "取消按钮不交出勾选结果")]
    public void CancelingYieldsNoResult()
    {
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "提示", SampleTree());
        dialog.Layout(new System.Drawing.Size(80, 20));

        dialog.Buttons[0].InvokeCommand(Command.Accept);

        Assert.Null(dialog.Result);
    }

    [Fact(DisplayName = "确定按钮交出勾选路径")]
    public void AcceptingTheConfirmButtonYieldsTheCheckedPaths()
    {
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "提示", SampleTree());
        dialog.Layout(new System.Drawing.Size(80, 20));

        dialog.Buttons[1].InvokeCommand(Command.Accept);

        Assert.Equal(["file/read"], dialog.Result ?? []);
    }

    [Fact(DisplayName = "空勾选模型确认交出空集合")]
    public void EmptySelectionYieldsAnEmptyList()
    {
        using TuiInteractionPort.CheckTreeDialog dialog = new(
            "修改工具",
            "提示",
            new CheckTree([new CheckNode("GetLocalTime", "GetLocalTime", [], Checked: false)]));
        dialog.Layout(new System.Drawing.Size(80, 20));
        TreeView tree = Assert.Single(dialog.SubViews.OfType<TreeView>());
        Assert.True(tree.NewKeyDownEvent(Key.Enter));

        Assert.Empty(dialog.Result ?? []);
    }

    [Fact(DisplayName = "没有工具节点时回车确认交出空集合")]
    public void AnEmptyTreeConfirmsAnEmptyList()
    {
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "没有可用工具", new CheckTree([]));
        dialog.Layout(new System.Drawing.Size(80, 20));
        TreeView tree = Assert.Single(dialog.SubViews.OfType<TreeView>());

        Assert.True(tree.NewKeyDownEvent(Key.Enter));

        Assert.Empty(dialog.Result ?? []);
    }

    [Fact(DisplayName = "单子分支不向上合并，目录外路径保持原条目而不扩大放行范围")]
    public void ASingleChildBranchDoesNotBroadenAnUnknownEntry()
    {
        CheckTree tree = new(
        [
            new CheckNode(
                "mcp",
                "mcp",
                [new CheckNode("files", "mcp/files", [], Checked: true)]),
        ]);
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "提示", tree);
        dialog.Layout(new System.Drawing.Size(80, 20));
        TreeView view = Assert.Single(dialog.SubViews.OfType<TreeView>());
        Assert.True(view.NewKeyDownEvent(Key.Enter));

        Assert.Equal(["mcp/files"], dialog.Result ?? []);
    }

    [Fact(DisplayName = "新勾选的叶节点交出自身路径")]
    public void CheckingALeafEmitsItsPath()
    {
        CheckTree tree = new(
        [
            new CheckNode(
                "file",
                "file",
                [
                    new CheckNode(
                        "read",
                        "file/read",
                        [new CheckNode("ReadFile", "file/read/ReadFile", [], Checked: false, Known: true)],
                        Known: true),
                ],
                Known: true),
        ]);
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "提示", tree);
        dialog.Layout(new System.Drawing.Size(80, 20));
        TreeView view = Assert.Single(dialog.SubViews.OfType<TreeView>());
        TreeNode file = (TreeNode)view.Objects!.First(node => ((TreeNode)node).Text == "file");
        TreeNode read = (TreeNode)file.Children[0];
        TreeNode leaf = (TreeNode)read.Children[0];
        view.SelectedObject = leaf;

        view.NewKeyDownEvent(Key.Space);
        Assert.Equal(CheckState.Checked, view.GetCheckState(leaf));

        Assert.True(view.NewKeyDownEvent(Key.Enter));

        Assert.Equal(["file/read/ReadFile"], dialog.Result ?? []);
    }

    [Fact(DisplayName = "目录外的多子分支不合并成父路径，逐项交出勾选的子节点")]
    public void CheckedUnknownBranchEmitsCheckedChildren()
    {
        CheckTree tree = new(
        [
            new CheckNode(
                "mcp",
                "mcp",
                [
                    new CheckNode("a", "mcp/a", [], Checked: true),
                    new CheckNode("b", "mcp/b", [], Checked: true),
                ]),
        ]);
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "提示", tree);
        dialog.Layout(new System.Drawing.Size(80, 20));
        TreeView view = Assert.Single(dialog.SubViews.OfType<TreeView>());
        Assert.True(view.NewKeyDownEvent(Key.Enter));

        Assert.Equal(["mcp/a", "mcp/b"], dialog.Result ?? []);
    }

    [Fact(DisplayName = "新勾选的根级叶节点交出自身路径")]
    public void CheckingARootLeafEmitsItsPath()
    {
        CheckTree tree = new(
            [new CheckNode("GetLocalTime", "GetLocalTime", [], Checked: false, Known: true)]);
        using TuiInteractionPort.CheckTreeDialog dialog = new("修改工具", "提示", tree);
        dialog.Layout(new System.Drawing.Size(80, 20));
        TreeView view = Assert.Single(dialog.SubViews.OfType<TreeView>());
        TreeNode leaf = (TreeNode)view.Objects!.Single();
        view.SelectedObject = leaf;

        view.NewKeyDownEvent(Key.Space);
        Assert.Equal(CheckState.Checked, view.GetCheckState(leaf));
        Assert.True(view.NewKeyDownEvent(Key.Enter));

        Assert.Equal(["GetLocalTime"], dialog.Result ?? []);
    }

    private static CheckTree SampleTree() =>
        new(
        [
            new CheckNode(
                "file",
                "file",
                [
                    new CheckNode(
                        "read",
                        "file/read",
                        [new CheckNode("ReadFile", "file/read/ReadFile", [], Checked: true, Known: true)],
                        Checked: true,
                        Known: true),
                    new CheckNode(
                        "write",
                        "file/write",
                        [new CheckNode("WriteFile", "file/write/WriteFile", [], Known: true)],
                        Known: true),
                ],
                Known: true),
        ]);
}
