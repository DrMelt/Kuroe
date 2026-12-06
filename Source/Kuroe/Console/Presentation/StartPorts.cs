using Kuroe.Console.Input;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>开始端口的一行：端口与来源分类。内容端口要用户填，其余只作只读项。</summary>
/// <param name="Port">开始端口。</param>
internal sealed record StartPortLine(FlowStartPortView Port)
{
    /// <summary>该端口是否要用户填写内容。</summary>
    public bool Editable => Port.InputKind == FlowStartKind.Content;

    /// <summary>该端口在表单里的项：内容端口是可编辑字段，其余端口是标明来源的只读项。</summary>
    public FormItem FormItem => Port.InputKind switch
    {
        FlowStartKind.Content => new FormField(Port.Name, Port.Default, Multiline: true),
        FlowStartKind.Fixed => new FormValue($"{Port.Name} · 固定值", Port.Value ?? string.Empty, Tone.Hint),
        FlowStartKind.Host => new FormValue($"{Port.Name} · 宿主绑定", Port.HostInput ?? string.Empty, Tone.Hint),
        _ => new FormValue($"{Port.Name} · 自动放行", "自动放行", Tone.Hint),
    };
}

/// <summary>流程开始端口的分类：可填的内容端口与只读项分开，分类与表单项文案只在这里出现。</summary>
internal static class StartPorts
{
    /// <summary>按声明顺序给出全部开始端口行。</summary>
    /// <param name="flow">流程模板。</param>
    public static IReadOnlyList<StartPortLine> Of(FlowTemplateView flow) =>
        [.. flow.StartPorts.Select(port => new StartPortLine(port))];

    /// <summary>要用户填写内容的开始端口行，按声明顺序。</summary>
    /// <param name="flow">流程模板。</param>
    public static IReadOnlyList<StartPortLine> Editable(FlowTemplateView flow) =>
        [.. Of(flow).Where(line => line.Editable)];

    /// <summary>开始端口的表单项，按声明顺序，可填端口是可编辑字段，其余端口是只读项。</summary>
    /// <param name="flow">流程模板。</param>
    public static IReadOnlyList<FormItem> Items(FlowTemplateView flow) =>
        [.. Of(flow).Select(line => line.FormItem)];
}