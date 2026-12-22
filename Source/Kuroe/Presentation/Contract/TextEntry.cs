namespace Kuroe.Presentation.Contract;

/// <summary>单行与凭据输入的取值规则：前后空白去掉，空内容视为取消。掩码显示由界面承担，取值规则与掩码无关。</summary>
public static class TextEntry
{
    /// <summary>读入的文本，空或全空白时为空以表示取消。</summary>
    public static string? Accepted(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
