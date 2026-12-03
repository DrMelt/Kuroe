using Kuroe.ConsoleTui.Input;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Ports;

/// <summary>页面内容的一行：文本与色调。内容来源只给行，渲染由界面决定。</summary>
internal sealed record ContentLine(string Text, Tone Tone);

/// <summary>页面内容来源：按页面路径给出正文。页面尚未接入时给出提示行，容器不关心内容从哪来。</summary>
internal interface IPageContent
{
    /// <summary>取该页面的正文行。</summary>
    IReadOnlyList<ContentLine> Read(PagePath path);
}