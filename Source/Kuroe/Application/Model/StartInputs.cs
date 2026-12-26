using System.Collections.Frozen;

namespace Kuroe.Application.Model;

/// <summary>提交任务时给出的一个开始输入：开始端口名与文本。</summary>
public readonly record struct StartInput(PortName Port, string Text);

/// <summary>任务的开始输入表：按开始端口给出的文本。</summary>
public sealed class StartInputs
{
    private readonly List<StartInput> _values;

    /// <summary>按提交顺序建立输入表，每项文本去掉两端空白。</summary>
    public StartInputs(IReadOnlyList<StartInput> values) =>
        _values = [.. values.Select(value => value with { Text = value.Text.Trim() })];

    /// <summary>按提交顺序排列的输入。</summary>
    public IReadOnlyList<StartInput> Values => _values;

    /// <summary>只含一个端口与文本的输入表。</summary>
    public StartInputs(PortName port, string text)
        : this([new StartInput(port, text)])
    {
    }

    /// <summary>按端口取输入文本，未给出时为空。</summary>
    public string? Text(PortName port)
    {
        foreach (StartInput value in _values)
        {
            if (value.Port == port)
            {
                return value.Text;
            }
        }

        return null;
    }
}

/// <summary>按端口读取的文本表。</summary>
public sealed class FlowTexts(IReadOnlyDictionary<PortName, string> texts)
{
    /// <summary>空文本表。</summary>
    public static FlowTexts Empty { get; } = new(FrozenDictionary<PortName, string>.Empty);

    /// <summary>全部端口文本。</summary>
    public IReadOnlyDictionary<PortName, string> Texts { get; } = texts;

    /// <summary>按端口取文本，未给出时为空。</summary>
    public string? Text(PortName port) => Texts.GetValueOrDefault(port);
}
