namespace Kuroe.Console.PortContract;

/// <summary>工具树的一项：完整路径、叶名、说明、参数表与配置形态。只读条目，调用体不进入这一层。</summary>
/// <param name="Path">工具在层级里的完整路径，按 / 分段。</param>
/// <param name="Name">路径末段，叶行显示的函数名。</param>
/// <param name="Description">给模型的说明。</param>
/// <param name="Parameters">参数表文本，取自宿主的参数展示。</param>
/// <param name="Configuration">文件里声明的配置形态，不是配置文件声明的工具时为空。</param>
internal sealed record ToolCatalogEntry(
    string Path,
    string Name,
    string Description,
    string Parameters,
    string? Configuration);

/// <summary>全部可用工具的只读入口：只给条目，成树与呈现由展示层决定，不触发任何调用。</summary>
internal interface IToolCatalog
{
    /// <summary>全部工具条目，按声明顺序。</summary>
    IReadOnlyList<ToolCatalogEntry> All();
}