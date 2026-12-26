using System.Collections.Frozen;

using ErrorOr;
using Kuroe.Cli.ViewComponent;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Cli;

/// <summary>stdout 与 stderr 的写出口。stdout 承载主要结果，stderr 承载问题与用量，全部写入串行。</summary>
internal sealed class CliOutput(TextWriter output, TextWriter error)
{
    private static readonly FrozenSet<string> MainFormats = FrozenSet.ToFrozenSet(
        ["kuroe.record.assistant.reply.v1", "kuroe.record.command.output.v1"],
        StringComparer.Ordinal);

    private readonly Lock _gate = new();
    private bool _lineOpen;

    /// <summary>写出文本，不补换行。</summary>
    public void Text(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        lock (_gate)
        {
            output.Write(text);
            output.Flush();
            _lineOpen = !text.EndsWith('\n');
        }
    }

    /// <summary>写出完整一行。</summary>
    public void Line(string text = "")
    {
        lock (_gate)
        {
            output.WriteLine(text);
            output.Flush();
            _lineOpen = false;
        }
    }

    /// <summary>结束当前未闭合的行。</summary>
    public void EnsureLine()
    {
        lock (_gate)
        {
            if (!_lineOpen)
            {
                return;
            }

            output.WriteLine();
            output.Flush();
            _lineOpen = false;
        }
    }

    /// <summary>写一行提示到 stderr。</summary>
    public void Hint(string text) => ErrorLine(text);

    /// <summary>写一行错误到 stderr。</summary>
    public void ErrorLine(string text)
    {
        lock (_gate)
        {
            error.WriteLine(text);
            error.Flush();
        }
    }

    /// <summary>写出一条记录变化。主要结果写 stdout，问题条目写 stderr，其余不输出。</summary>
    public void Record(ProcessRecordChange change)
    {
        if (MainFormats.Contains(change.Entry.Format))
        {
            Text(change.Added ? change.Entry.Text : change.Delta);
            return;
        }

        if (!change.Added
            || change.Entry.Level is not (ProcessRecordLevel.Warning or ProcessRecordLevel.Error))
        {
            return;
        }

        string[] lines = PlainText.Lines(change.Entry.Text);
        lock (_gate)
        {
            error.WriteLine($"{change.Entry.Label} {lines[0]}");
            for (int index = 1; index < lines.Length; index++)
            {
                error.WriteLine(lines[index]);
            }

            error.Flush();
        }
    }

    /// <summary>按错误码与说明输出全部错误。</summary>
    public void Report(IEnumerable<Error> errors)
    {
        foreach (Error failure in errors)
        {
            ErrorLine($"错误：{failure.Code}：{failure.Description}");
        }
    }
}
