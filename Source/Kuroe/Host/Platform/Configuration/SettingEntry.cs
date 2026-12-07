namespace Kuroe.Host.Platform.Configuration;

/// <summary>一个设置项：规范路径、项名、当前生效值文本、用户层是否设置了该项与取值的书写提示。用户层设成与默认值相同的值时 FromUserLayer 仍为真。</summary>
/// <param name="Path">规范路径。</param>
/// <param name="Name">项名。</param>
/// <param name="Value">当前生效值文本。</param>
/// <param name="FromUserLayer">用户层是否设置了该项。</param>
/// <param name="ValueHint">取值的书写提示，没有时为空串。</param>
public sealed record SettingEntry(
    string Path,
    string Name,
    string Value,
    bool FromUserLayer,
    string ValueHint = "");
