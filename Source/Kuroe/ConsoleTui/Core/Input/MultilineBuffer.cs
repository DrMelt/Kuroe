using System.Text;

namespace Kuroe.ConsoleTui.Input;

/// <summary>多行输入的缓冲区：回车换行，单独一行 <see cref="Terminator"/> 提交，空内容视为取消。
/// 可带初值，初值逐行进入缓冲区，提交时原样交出，退格到行首时可逐行取回改写。
/// 判定不依赖界面库，界面只把按键与终止交进来。</summary>
internal sealed class MultilineBuffer
{
    /// <summary>独占一行时表示提交的终止行。</summary>
    public const string Terminator = ";;";

    private readonly StringBuilder _text = new();

    /// <summary>可带初值的缓冲区，初值按行进入内容，仍可继续输入。</summary>
    /// <param name="initial">初值，可为空；换行按系统默认写法归一，末尾换行不计入内容。</param>
    public MultilineBuffer(string? initial = null)
    {
        if (initial is not { Length: > 0 } text)
        {
            return;
        }

        foreach (string line in text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n'))
        {
            _text.Append(line).Append('\n');
        }
    }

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

    /// <summary>取回缓冲区的最后一行，供退格到行首时接着改写。缓冲区为空时返回假。</summary>
    /// <param name="line">取回的一行，不含量行尾换行。</param>
    public bool TryTakeLastLine(out string line)
    {
        line = string.Empty;
        if (_text.Length == 0)
        {
            return false;
        }

        string text = _text.ToString(0, _text.Length - 1);
        int breakAt = text.LastIndexOf('\n');
        line = breakAt < 0 ? text : text[(breakAt + 1)..];
        _text.Length = breakAt < 0 ? 0 : breakAt + 1;

        return true;
    }

    /// <summary>提交：去掉尾部换行，空内容返回空以表示取消。</summary>
    public string? Submit()
    {
        string text = Text.TrimEnd('\n');

        return text.Length == 0 ? null : text;
    }
}