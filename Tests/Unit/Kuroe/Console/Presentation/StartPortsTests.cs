using Kuroe.Console.Presentation;
using Kuroe.Kernel.Presentation.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>开始端口的分类：内容端口要用户填，固定值、宿主绑定与自动放行的端口只作只读行。</summary>
public sealed class StartPortsTests
{
    [Fact(DisplayName = "只有内容端口是可填的，其余三类各给自己的一行只读展示")]
    public void Only_content_ports_are_editable()
    {
        FlowTemplateView flow = TaskSnapshots.Template(
            new FlowStartPortView("目标", "Text", null, "默认目标", null, FlowStartKind.Content, null),
            new FlowStartPortView("固定", "Text", null, null, "写死的值", FlowStartKind.Fixed, null),
            new FlowStartPortView("宿主", "Text", null, null, null, FlowStartKind.Host, "目标输入"),
            new FlowStartPortView("放行", "Text", null, null, null, FlowStartKind.Automatic, null));

        Assert.Equal(["目标"], StartPorts.Editable(flow).Select(line => line.Port.Name));
        Assert.Equal(
            ["固定=写死的值", "宿主 ← 宿主 目标输入", "放行 · 自动放行"],
            StartPorts.ReadOnlyLines(flow));
    }

    [Fact(DisplayName = "没有只读端口时不给只读行，也不会把可填端口混进来")]
    public void Content_only_flows_have_no_read_only_lines()
    {
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content));

        Assert.Empty(StartPorts.ReadOnlyLines(flow));
        Assert.Single(StartPorts.Editable(flow));
    }
}