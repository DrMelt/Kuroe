namespace Kuroe.Presentation.Contract;

/// <summary>多字段表单中的一项：标题、标题旁的提示与可编辑或只读的形态。标题是字段名，提示说明来源或可留空，取值按形态交回调用方。</summary>
/// <param name="Label">字段标题。</param>
public abstract record FormItem(string Label)
{
    /// <summary>标题右侧的提示，没有时为空。</summary>
    public abstract string? Hint { get; }
}

/// <summary>可编辑字段：初值、掩码、可留空与多行。取值原样交回调用方。</summary>
/// <param name="Label">字段标题。</param>
/// <param name="Initial">初始值，没有时为空。</param>
/// <param name="Secret">输入是否按掩码回显。</param>
/// <param name="Optional">字段是否允许留空。</param>
/// <param name="Multiline">输入是否多行，回车换行。</param>
public sealed record FormField(
    string Label,
    string? Initial = null,
    bool Secret = false,
    bool Optional = false,
    bool Multiline = false) : FormItem(Label)
{
    /// <inheritdoc/>
    public override string? Hint => Optional ? "可留空" : null;
}

/// <summary>只读项：标题、取值与来源，只作展示，不参与输入与取值。来源在标题右侧提示。</summary>
/// <param name="Label">字段标题。</param>
/// <param name="Value">展示取值。</param>
/// <param name="Source">来源提示，没有时为空。</param>
public sealed record FormValue(string Label, string Value, string? Source = null) : FormItem(Label)
{
    /// <inheritdoc/>
    public override string? Hint => Source;
}
