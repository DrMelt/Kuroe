namespace Kuroe.Host.Ability.Tool.FileAccess.Shared;

/// <summary>文本搜索的收集策略：展示预算、出现次数上限、每文件首个匹配与是否返回匹配内容。</summary>
/// <param name="CharacterBudget">展示字符预算，按位置开销与返回的匹配内容累计。</param>
/// <param name="OccurrenceLimit">出现次数上限，达到后停止扫描。</param>
/// <param name="FirstPerFile">每个文件只收集首个匹配。</param>
/// <param name="IncludeText">是否返回匹配内容与完整长度。</param>
public readonly record struct TextSearchOptions(
    int CharacterBudget,
    int OccurrenceLimit,
    bool FirstPerFile = false,
    bool IncludeText = false);
