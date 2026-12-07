using ErrorOr;
using Kuroe.Console.Ports;

namespace Kuroe.Console.Presentation;

/// <summary>页面无法定位时的两种收场：尚未接入的提示与逐条错误说明。内容来源与各页共用这一处。</summary>
internal static class PageFallbacks
{
    /// <summary>页面尚未接入或标识无法定位时的提示。</summary>
    public static PageDocument Missing() => PageDocument.Text([PageLine.Hint(PageNames.Missing)]);

    /// <summary>取不到数据时逐条写出错误说明。</summary>
    /// <param name="errors">错误集合。</param>
    public static PageDocument Failure(IReadOnlyList<Error> errors) =>
        PageDocument.Text([.. errors.Select(error => PageLine.Error(error.Description))]);

    /// <summary>读取内容抛异常时的一页。</summary>
    /// <param name="message">异常说明。</param>
    public static PageDocument ReadFailure(string message) =>
        PageDocument.Text([PageLine.Error($"页面读取失败：{message}")]);
}