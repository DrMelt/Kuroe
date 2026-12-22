namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>文本搜索的结果：匹配集合与扫描计数。</summary>
/// <param name="Matches">匹配集合，按文件与匹配起点排序，每个匹配一项。</param>
/// <param name="ScannedFiles">扫描的文件数，包含二进制判定跳过与读取失败的文件。</param>
public sealed record TextSearchResult(
    IReadOnlyList<TextSearchMatch> Matches,
    int ScannedFiles);