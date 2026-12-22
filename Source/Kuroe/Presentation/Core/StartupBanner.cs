using Kuroe.Presentation.Contract;
using Kuroe.Application.Contract;

namespace Kuroe.Presentation;

/// <summary>首屏横幅的给出：只在主菜单首次读取时给出一次，之后回到主菜单不再显示。</summary>
/// <param name="summary">启动摘要。</param>
public sealed class StartupBanner(StartupSummary summary)
{
    private bool _shown;

    /// <summary>取这一次主菜单该显示的横幅行，已经不是首次读取时为空。</summary>
    public IReadOnlyList<PageLine> Next()
    {
        if (_shown)
        {
            return [];
        }

        _shown = true;

        return BannerLines.Of(summary);
    }
}
