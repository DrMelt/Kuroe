using ErrorOr;
using Kuroe.ConsoleTui.Ports;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>页面无法定位时的两种收场：尚未接入的提示与逐条错误说明。内容来源与各页共用这一处。</summary>
internal static class PageFallbacks
{
    /// <summary>页面尚未接入或标识无法定位时的提示。</summary>
    public static PageView Missing() => PageView.Text([new ContentLine(PageNames.Missing, Tone.Hint)]);

    /// <summary>取不到数据时逐条写出错误说明。</summary>
    /// <param name="errors">错误集合。</param>
    public static PageView Failure(IReadOnlyList<Error> errors) =>
        PageView.Text([.. errors.Select(error => new ContentLine(error.Description, Tone.Error))]);
}