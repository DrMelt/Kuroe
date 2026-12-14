using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>页面上的一行文本与其呈现色调。文本只表达内容，色调只表达语义，
/// 界面库类型与外观在适配一处出现。</summary>
/// <param name="Text">行文本。</param>
/// <param name="Tone">呈现色调。</param>
internal sealed record PageLine(string Text, Tone Tone)
{
    /// <summary>正文的一行。</summary>
    /// <param name="text">行文本。</param>
    public static PageLine Plain(string text) => new(text, Tone.Normal);

    /// <summary>提示的一行。</summary>
    /// <param name="text">行文本。</param>
    public static PageLine Hint(string text) => new(text, Tone.Hint);

    /// <summary>错误的一行。</summary>
    /// <param name="text">行文本。</param>
    public static PageLine Error(string text) => new(text, Tone.Error);
}