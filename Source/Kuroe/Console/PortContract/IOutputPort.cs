using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>上屏出口：通知、错误与指引都只经它写出一行，界面占用期间由调用方排队后再交给它。</summary>
internal interface IOutputPort
{
    /// <summary>写出一行带色调的文本。</summary>
    void Line(string text, Tone tone);
}