using Kuroe.Console.Input;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Presentation.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>开始端口的分类：内容端口是可编辑字段，固定值、宿主绑定与自动放行的端口是标明来源的只读项。</summary>
public sealed class StartPortsTests
{
    [Fact(DisplayName = "只有内容端口是可填的，其余三类各给自己的一项只读展示")]
    public void Only_content_ports_are_editable()
    {
        FlowTemplateView flow = TaskSnapshots.Template(
            new FlowStartPortView("目标", "Text", null, "默认目标", null, FlowStartKind.Content, null),
            new FlowStartPortView("固定", "Text", null, null, "写死的值", FlowStartKind.Fixed, null),
            new FlowStartPortView("宿主", "Text", null, null, null, FlowStartKind.Host, "目标输入"),
            new FlowStartPortView("放行", "Text", null, null, null, FlowStartKind.Automatic, null));

        Assert.Equal(["目标"], StartPorts.Editable(flow).Select(line => line.Port.Name));

        IReadOnlyList<FormItem> items = StartPorts.Items(flow);
        FormField field = Assert.IsType<FormField>(items[0]);
        Assert.Equal("目标", field.Label);
        Assert.Equal("默认目标", field.Initial);
        Assert.True(field.Multiline);

        AssertReadOnly(items[1], "固定", "写死的值", "固定值");
        AssertReadOnly(items[2], "宿主", "目标输入", "宿主绑定");
        AssertReadOnly(items[3], "放行", "—", "自动放行");
    }

    [Fact(DisplayName = "没有只读端口时只给可填字段，顺序与声明一致")]
    public void Content_only_flows_have_only_fields()
    {
        FlowTemplateView flow = TaskSnapshots.Template(
            TaskSnapshots.Port("目标", FlowStartKind.Content));

        Assert.Single(StartPorts.Editable(flow));
        FormField field = Assert.IsType<FormField>(Assert.Single(StartPorts.Items(flow)));
        Assert.Equal("目标", field.Label);
    }

    /// <summary>只读项标题取端口名，取值与来源分列。</summary>
    private static void AssertReadOnly(FormItem item, string label, string value, string hint)
    {
        FormValue readOnly = Assert.IsType<FormValue>(item);
        Assert.Equal(label, readOnly.Label);
        Assert.Equal(value, readOnly.Value);
        Assert.Equal(hint, readOnly.Hint);
    }
}