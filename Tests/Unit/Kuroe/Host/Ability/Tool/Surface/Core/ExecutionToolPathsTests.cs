using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Surface.Tests;

/// <summary>执行工具路径：声明的白名单在前，按输出端口附上交回能力，所有执行都带上报、撤回与查看通道，宿主附加路径排在最后。</summary>
public sealed class ExecutionToolPathsTests
{
    [Fact(DisplayName = "声明排在最前其后是能力路径与契约工具")]
    public void DeclarationLeadsTheCapabilityPathsAndContractToolsFollow() =>
        Assert.Equal(
            ["ReadFile", "SubmitPortValues", "ReportCannotComplete", "WithdrawCannotComplete", "GetStatus"],
            ExecutionToolPaths.For([new ToolPath("ReadFile")], [Port("结论", ExecutionPortKind.Text)], [])
                .Select(path => path.Value));

    [Fact(DisplayName = "文本端口授予端口契约工具")]
    public void TextPortsGrantThePortContractTool() =>
        Assert.Equal(
            ["SubmitPortValues", "ReportCannotComplete", "WithdrawCannotComplete", "GetStatus"],
            ExecutionToolPaths.For(Array.Empty<ToolPath>(), [Port("结论", ExecutionPortKind.Text)], [])
                .Select(path => path.Value));

    [Fact(DisplayName = "信号端口授予端口契约工具")]
    public void SignalPortsGrantThePortContractTool() =>
        Assert.Equal(
            ["SubmitPortValues", "ReportCannotComplete", "WithdrawCannotComplete", "GetStatus"],
            ExecutionToolPaths.For(Array.Empty<ToolPath>(), [Port("完成", ExecutionPortKind.Signal)], [])
                .Select(path => path.Value));

    [Fact(DisplayName = "上下文端口保留执行通道")]
    public void ContextPortsKeepTheExecutionChannels() =>
        Assert.Equal(
            ["ReportCannotComplete", "WithdrawCannotComplete", "GetStatus"],
            ExecutionToolPaths.For(Array.Empty<ToolPath>(), [Port("上下文", ExecutionPortKind.Context)], [])
                .Select(path => path.Value));

    [Fact(DisplayName = "没有输出端口的节点保留执行通道")]
    public void ANodeWithoutOutputPortsKeepsTheExecutionChannels() =>
        Assert.Equal(
            ["ReportCannotComplete", "WithdrawCannotComplete", "GetStatus"],
            ExecutionToolPaths.For(Array.Empty<ToolPath>(), [], []).Select(path => path.Value));

    [Fact(DisplayName = "声明路径接受文本形式")]
    public void DeclaredPathsAcceptTheTextualForm() =>
        Assert.Equal(
            ["file/read/ReadFile", "ReportCannotComplete", "WithdrawCannotComplete", "GetStatus"],
            ExecutionToolPaths.For(["file/read/ReadFile"], [], []).Select(path => path.Value));

    [Fact(DisplayName = "宿主附加路径追加在契约通道之后且不受白名单限制")]
    public void AddedPathsFollowTheContractChannels() =>
        Assert.Equal(
            ["ReadFile", "ReportCannotComplete", "WithdrawCannotComplete", "GetStatus", "GetToolSchema"],
            ExecutionToolPaths.For(
                    [new ToolPath("ReadFile")],
                    [],
                    [new ToolPath("GetToolSchema")])
                .Select(path => path.Value));

    private static ExecutionOutputPort Port(string name, ExecutionPortKind kind) =>
        new(new ExecutionPortName(name), kind, kind != ExecutionPortKind.Context, false);
}