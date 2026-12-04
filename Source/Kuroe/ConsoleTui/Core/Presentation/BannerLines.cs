using Kuroe.ConsoleTui.Ports;
using Kuroe.Kernel.Presentation.Shared;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>首屏横幅：按启动摘要给出当前模型、目录规模与流程规模，缺提供商、模型或工具时给指引。
/// 只在主菜单首次读取时给出，回到主菜单不再显示。只给行，渲染由界面决定。</summary>
internal static class BannerLines
{
    /// <summary>横幅的正文行。</summary>
    /// <param name="summary">启动摘要。</param>
    public static IReadOnlyList<ContentLine> Of(StartupSummary summary)
    {
        List<ContentLine> lines =
        [
            new($"Kuroe 已启动，当前模型 {summary.Model}。", Tone.Normal),
            new(
                $"目录中有 {summary.Providers} 个提供商、{summary.Models} 个模型，流程模板 {summary.Flows} 条。",
                Tone.Hint),
        ];

        if (summary.Providers == 0)
        {
            lines.Add(new(StartupGuidance.AddProvider, Tone.Hint));
        }

        if (summary.Models == 0 && summary.Providers > 0)
        {
            lines.Add(new(StartupGuidance.AddModel, Tone.Hint));
        }

        if (summary.Tools == 0)
        {
            lines.Add(new(StartupGuidance.AddTool, Tone.Hint));
        }

        lines.Add(new(StartupGuidance.Keys, Tone.Hint));

        return lines;
    }
}

/// <summary>启动期缺少提供商、模型或工具时的处理指引，文案只在这里出现。</summary>
internal static class StartupGuidance
{
    /// <summary>目录里没有提供商时的指引。</summary>
    public const string AddProvider = "先在「模型与提供商」菜单添加提供商，再注册模型。";

    /// <summary>目录里有提供商但没有模型时的指引。</summary>
    public const string AddModel = "在「模型与提供商」菜单把模型注册到提供商，再选中当前模型。";

    /// <summary>没有可用工具时的指引。</summary>
    public const string AddTool = "当前没有可用工具，检查是否注册了工具载体、载体是否声明了函数。";

    /// <summary>按键说明。</summary>
    public const string Keys = "回车进入选中项，方向键切换菜单项，Esc 返回上一级。";
}