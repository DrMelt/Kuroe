namespace Kuroe.Host.Ability.Tool.FileAccess.Shared;

/// <summary>文本搜索的结果：匹配集合、扫描计数、出现次数与结果是否达到展示预算。</summary>
/// <param name="Matches">匹配集合，按文件与匹配起点排序，每个匹配一项。</param>
/// <param name="ScannedFiles">扫描的文件数，包含二进制判定跳过与读取失败的文件。</param>
/// <param name="Occurrences">已收集的非重叠匹配次数。</param>
/// <param name="Truncated">展示预算耗尽，之后的匹配未收集。</param>
public sealed record TextSearchResult(
    IReadOnlyList<TextSearchMatch> Matches,
    int ScannedFiles,
    int Occurrences,
    bool Truncated = false);