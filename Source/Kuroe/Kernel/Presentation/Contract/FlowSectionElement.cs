namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>表现段里的一个元素，取字段、文本、表格、树四种之一。元素只承载呈现内容，不携带布局、焦点与命令。</summary>
public abstract record FlowSectionElement
{
    /// <summary>元素的语义色调，未给出时为普通。</summary>
    public FlowTone Tone { get; init; } = FlowTone.Normal;

    /// <summary>一个字段：名称与取值。</summary>
    /// <param name="Name">字段名。</param>
    /// <param name="Value">字段取值。</param>
    public sealed record Field(string Name, string Value) : FlowSectionElement;

    /// <summary>若干行文本，按给出顺序呈现。</summary>
    /// <param name="Lines">文本行。</param>
    public sealed record Text(IReadOnlyList<string> Lines) : FlowSectionElement;

    /// <summary>一张表格：表头与行，每行的列数与表头一致。</summary>
    /// <param name="Headers">表头。</param>
    /// <param name="Rows">表格行。</param>
    public sealed record Table(
        IReadOnlyList<string> Headers,
        IReadOnlyList<IReadOnlyList<string>> Rows) : FlowSectionElement;

    /// <summary>一棵树：根层节点与各自的子节点。</summary>
    /// <param name="Nodes">根层节点。</param>
    public sealed record Tree(IReadOnlyList<FlowSectionNode> Nodes) : FlowSectionElement;
}