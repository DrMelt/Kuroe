using ErrorOr;

namespace Kuroe.Host.Ability.Tool.FileAccess.Shared;

/// <summary>根目录内的文本搜索：展开路径范围，按名称筛选与查找模式筛选，匹配行文本累计到预算或出现次数达到上限后停止收集。</summary>
public interface IFileSearch
{
    /// <summary>按路径范围、名称筛选与文本搜索。单个文件读取失败跳过。</summary>
    /// <param name="selection">路径范围与名称筛选。</param>
    /// <param name="query">查找条件。</param>
    /// <param name="characterBudget">匹配行文本的字符预算。</param>
    /// <param name="occurrenceLimit">出现次数上限，累计的非重叠出现次数达到该值后停止扫描。</param>
    /// <param name="firstPerFile">每个文件只收集首个匹配行。</param>
    ErrorOr<TextSearchResult> Search(
        FileSelection selection,
        TextQuery query,
        int characterBudget,
        int occurrenceLimit = int.MaxValue,
        bool firstPerFile = false);
}