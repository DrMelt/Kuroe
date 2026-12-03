using System.Text;

namespace Kuroe.ConsoleTui.Input;

/// <summary>多行输入的缓冲区：回车换行，单独一行 <see cref="Terminator"/> 提交，空内容视为取消。
/// 判定不依赖界面库，界面只把按键与终止交进来。</summary>
internal sealed class MultilineBuffer
{
    /// <summary>独占一行时表示提交的终止行。</summary>
    public const string Terminator = ";;";

    private readonly StringBuilder _text = new();

    /// <summary>已输入的内容，未提交时包含尚未结束的当前行。</summary>
    public string Text => _text.ToString();

    /// <summary>该行是否为终止行。终止行只表示提交，不进入内容。</summary>
    public static bool IsTerminator(string line) => string.Equals(line, Terminator, StringComparison.Ordinal);

    /// <summary>追加一行文本并换行。终止行不进入内容。</summary>
    public void AppendLine(string line)
    {
        if (IsTerminator(line))
        {
            return;
        }

        _text.Append(line).Append('\n');
    }

    /// <summary>提交：去掉尾部换行，空内容返回空以表示取消。</summary>
    public string? Submit()
    {
        string text = Text.TrimEnd('\n');

        return text.Length == 0 ? null : text;
    }
}