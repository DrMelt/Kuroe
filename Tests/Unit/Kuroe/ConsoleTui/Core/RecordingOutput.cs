using Kuroe.ConsoleTui.Presentation;
using Kuroe.ConsoleTui.Ports;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>上屏端口替身：把写出的行记进列表，供断言顺序与色调。</summary>
internal sealed class RecordingOutput : IOutputPort
{
    private readonly List<(string Text, Tone Tone)> _lines = [];

    /// <summary>已写出的行，按写出顺序。</summary>
    public IReadOnlyList<(string Text, Tone Tone)> Lines => _lines;

    /// <inheritdoc/>
    public void Line(string text, Tone tone) => _lines.Add((text, tone));
}