using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>开始端口的一行：端口与来源分类。内容端口要用户填，其余只作只读呈现。</summary>
/// <param name="Port">开始端口。</param>
internal sealed record StartPortLine(FlowStartPortView Port)
{
    /// <summary>该端口是否要用户填写内容。</summary>
    public bool Editable => Port.InputKind == FlowStartKind.Content;

    /// <summary>只读端口的一行展示，可填端口不参与展示。</summary>
    public string ReadOnly => Port.InputKind switch
    {
        FlowStartKind.Fixed => $"{Port.Name}={Port.Value ?? string.Empty}",
        FlowStartKind.Host => $"{Port.Name} ← 宿主 {Port.HostInput}",
        _ => $"{Port.Name} · 自动放行",
    };
}

/// <summary>流程开始端口的分类：可填的内容端口与只读行分开，分类与只读行文案只在这里出现。</summary>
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

    /// <summary>只作只读呈现的开始端口行，按声明顺序。</summary>
    /// <param name="flow">流程模板。</param>
    public static IReadOnlyList<string> ReadOnlyLines(FlowTemplateView flow) =>
        [.. Of(flow).Where(line => !line.Editable).Select(line => line.ReadOnly)];
}