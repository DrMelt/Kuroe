using System.Text;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>按行读取文本的游标，保留每行在原文中的终止符。CRLF、CR 与 LF 都识别为行终止符，空流视为一行空行。</summary>
/// <param name="reader">文本来源。</param>
internal sealed class SourceLineCursor(TextReader reader)
{
    /// <summary>单次从文本来源读取的字符数。</summary>
    private const int BufferSize = 4096;

    private readonly TextReader _reader = reader;
    private readonly char[] _buffer = new char[BufferSize];
    private int _index;
    private int _count;
    private bool _anyLineRead;
    private bool _endedWithTerminator;
    private bool _trailingLineRead;

    /// <summary>读取一行，没有更多内容时返回假。</summary>
    public bool TryReadLine(out string text, out NewLineStyle? terminator)
    {
        if (AtTrailingLine())
        {
            _trailingLineRead = true;
            _anyLineRead = true;
            text = string.Empty;
            terminator = null;
            return true;
        }

        StringBuilder content = new();
        while (true)
        {
            int current = Peek();
            if (current < 0)
            {
                text = content.ToString();
                terminator = null;
                return content.Length > 0;
            }

            if (current == '\r')
            {
                Consume();
                if (Peek() == '\n')
                {
                    Consume();
                    terminator = NewLineStyle.CrLf;
                }
                else
                {
                    terminator = NewLineStyle.Cr;
                }

                _anyLineRead = true;
                _endedWithTerminator = true;
                text = content.ToString();
                return true;
            }

            if (current == '\n')
            {
                Consume();
                _anyLineRead = true;
                _endedWithTerminator = true;
                text = content.ToString();
                terminator = NewLineStyle.Lf;
                return true;
            }

            content.Append((char)Consume());
            _anyLineRead = true;
            _endedWithTerminator = false;
        }
    }

    /// <summary>跳过一行，没有更多内容时返回假。</summary>
    public bool TrySkipLine()
    {
        if (AtTrailingLine())
        {
            _trailingLineRead = true;
            _anyLineRead = true;
            return true;
        }

        bool any = false;
        while (true)
        {
            int current = Peek();
            if (current < 0)
            {
                return any;
            }

            any = true;
            _anyLineRead = true;
            Consume();
            if (current == '\r')
            {
                if (Peek() == '\n')
                {
                    Consume();
                }

                _endedWithTerminator = true;
                return true;
            }

            if (current == '\n')
            {
                _endedWithTerminator = true;
                return true;
            }

            _endedWithTerminator = false;
        }
    }

    /// <summary>当前位置是否还有终止符之后的空行，或空流的第一行空行。</summary>
    private bool AtTrailingLine() =>
        !_trailingLineRead
        && Peek() < 0
        && (_endedWithTerminator || !_anyLineRead);

    /// <summary>查看下一个字符，不移动读取位置。到达结尾时返回 -1。</summary>
    private int Peek()
    {
        if (_index < _count)
        {
            return _buffer[_index];
        }

        return Fill() ? _buffer[_index] : -1;
    }

    /// <summary>取下一个字符并移动读取位置。到达结尾时返回 -1。</summary>
    private int Consume()
    {
        int current = Peek();
        if (current < 0)
        {
            return -1;
        }

        _index++;
        return current;
    }

    /// <summary>从文本来源填充缓冲，到达结尾时返回假。</summary>
    private bool Fill()
    {
        _count = _reader.Read(_buffer, 0, _buffer.Length);
        _index = 0;
        return _count > 0;
    }
}