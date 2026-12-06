namespace Kuroe.Console.Input;

/// <summary>多字段表单中的一项：标签、初值、是否掩码、是否可留空与是否多行。标签是字段提示，取值原样交回调用方。</summary>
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
    bool Multiline = false);