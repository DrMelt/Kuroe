namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>文本搜索的收集策略：出现次数上限、每文件首个匹配与是否返回匹配内容。</summary>
/// <param name="OccurrenceLimit">出现次数上限，达到后停止扫描。</param>
/// <param name="FirstPerFile">每个文件只收集首个匹配。</param>
/// <param name="IncludeText">是否返回匹配内容与完整长度。</param>
public readonly record struct TextSearchOptions(
    int OccurrenceLimit,
    bool FirstPerFile = false,
    bool IncludeText = false);
