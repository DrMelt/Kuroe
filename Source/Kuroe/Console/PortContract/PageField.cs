using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>一个字段：标签、取值与呈现色调。字段只作呈现，不携带动作。</summary>
/// <param name="Label">字段标签。</param>
/// <param name="Value">字段取值。</param>
/// <param name="Tone">呈现色调。</param>
internal sealed record PageField(string Label, string Value, Tone Tone)
{
    /// <summary>字段的一行文本：标签与取值。</summary>
    public string Text => $"{Label}：{Value}";

    /// <summary>转成没有动作的条目，供条目视图承载。</summary>
    public PageEntry ToEntry() => new(null, Text, Tone);
}