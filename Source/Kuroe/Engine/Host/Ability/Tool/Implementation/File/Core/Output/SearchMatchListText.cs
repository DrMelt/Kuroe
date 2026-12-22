using System.Text;
using Kuroe.Host.Ability.Tool.FileAccess.Output;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.File.Output;

/// <summary>搜索匹配列表文本：按文件分组，相对路径一行，其后是带行号的匹配项。</summary>
/// <param name="Matches">匹配集合。</param>
/// <param name="Header">列表前的标题。</param>
/// <param name="Root">相对路径的基准目录。</param>
public readonly record struct SearchMatchListText(
    IReadOnlyList<TextSearchMatch> Matches,
    string Header,
    ResolvedPath Root)
{
    /// <summary>按文件分组的匹配文本，末尾不含换行。</summary>
    public override string ToString()
    {
        var text = new StringBuilder();
        text.Append(Header);
        text.Append('\n');
        foreach (IGrouping<ResolvedPath, TextSearchMatch> group in Matches.GroupBy(match => match.File))
        {
            text.Append(WorkspacePath.Relative(Root, group.Key));
            text.Append('\n');
            text.Append(new NumberedLineText(
                [.. group.Select(match => new NumberedLine(match.Line, DisplayText(match)))]).ToString());
            text.Append('\n');
        }

        return text.ToString().TrimEnd('\n');
    }

    /// <summary>匹配的展示文本，被截断时在内容后标注完整长度与展示长度。</summary>
    private static string DisplayText(TextSearchMatch match) =>
        match.Text is not { } text
            ? string.Empty
            : match.Truncated == true
                ? $"{text}（匹配共 {match.Length ?? text.Length} 字符，展示前 {text.Length} 字符）"
                : text;
}