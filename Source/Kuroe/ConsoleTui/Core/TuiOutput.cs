using ErrorOr;

namespace Kuroe.ConsoleTui;

/// <summary>启动与收口期的写出口。错误与提示一律写 stderr，不与全屏界面争用终端。</summary>
internal sealed class TuiOutput(TextWriter error)
{
    /// <summary>写出一行文本。</summary>
    public void Line(string text) => error.WriteLine(text);

    /// <summary>按错误码与说明写出全部错误。</summary>
    public void Report(IEnumerable<Error> errors)
    {
        foreach (Error failure in errors)
        {
            Line($"错误：{failure.Code}：{failure.Description}");
        }
    }

    /// <summary>写出不阻断启动的提示。</summary>
    public void Hint(IEnumerable<Error> warnings)
    {
        foreach (Error warning in warnings)
        {
            Line(warning.Description);
        }
    }
}