namespace Kuroe.Presentation;

/// <summary>展示语义色调：与 <see cref="Contract.Tone"/> 不同，用于表现元素的语义着色。</summary>
public enum PresentationTone
{
    /// <summary>正文。</summary>
    Normal,

    /// <summary>指引与次要信息。</summary>
    Hint,

    /// <summary>警告与等待。</summary>
    Warning,

    /// <summary>失败与错误。</summary>
    Error,

    /// <summary>完成与成功。</summary>
    Success,
}

/// <summary>一个表现段：标题与按序排列的表现元素。</summary>
public sealed record PresentationSection(string Title, IReadOnlyList<PresentationElement> Elements);

/// <summary>表现元素：字段、文本、表格或树。</summary>
public abstract record PresentationElement
{
    /// <summary>呈现色调。</summary>
    public PresentationTone Tone { get; init; } = PresentationTone.Normal;

    /// <summary>字段。</summary>
    public sealed record Field(string Name, string Value) : PresentationElement;

    /// <summary>文本行。</summary>
    public sealed record Text(IReadOnlyList<string> Lines) : PresentationElement;

    /// <summary>表格。</summary>
    public sealed record Table(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows) : PresentationElement;

    /// <summary>树节点。</summary>
    public sealed record Tree(IReadOnlyList<PresentationNode> Nodes) : PresentationElement;
}

/// <summary>表现树的节点：文本、子节点与色调。</summary>
public sealed record PresentationNode(string Label)
{
    /// <summary>呈现色调。</summary>
    public PresentationTone Tone { get; init; } = PresentationTone.Normal;

    /// <summary>子节点。</summary>
    public IReadOnlyList<PresentationNode> Children { get; init; } = [];
}
