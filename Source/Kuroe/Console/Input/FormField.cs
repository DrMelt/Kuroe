using Kuroe.Console.Presentation;

namespace Kuroe.Console.Input;

/// <summary>多字段表单中的一项：标签与可编辑或只读的形态。标签是字段提示，取值按形态交回调用方。</summary>
/// <param name="Label">字段提示。</param>
internal abstract record FormItem(string Label);

/// <summary>可编辑字段：初值、掩码、可留空与多行。取值原样交回调用方。</summary>
/// <param name="Label">字段提示。</param>
/// <param name="Initial">初始值，没有时为空。</param>
/// <param name="Secret">输入是否按掩码回显。</param>
/// <param name="Optional">字段是否允许留空。</param>
/// <param name="Multiline">输入是否多行，回车换行。</param>
internal sealed record FormField(
    string Label,
    string? Initial = null,
    bool Secret = false,
    bool Optional = false,
    bool Multiline = false) : FormItem(Label);

/// <summary>只读项：标签、取值与色调，只作展示，不参与输入与取值。</summary>
/// <param name="Label">字段提示。</param>
/// <param name="Value">展示取值。</param>
/// <param name="Tone">呈现色调。</param>
internal sealed record FormValue(string Label, string Value, Tone Tone) : FormItem(Label);