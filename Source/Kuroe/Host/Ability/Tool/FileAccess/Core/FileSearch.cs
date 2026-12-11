using System.Globalization;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Ability.Tool.FileAccess.Shared.FilePaths;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>根目录内的文本搜索：展开目录或文件范围，递归收集候选文件，按名称筛选与查找模式筛选，展示内容累计到预算或出现次数达到上限后停止收集。
/// 路径解析与边界沿用文件作用域，递归时跳过路径准入规则命中的目录、名称排除命中的目录与重解析点目录。匹配在原文上进行，换行符按普通字符参与匹配。</summary>
/// <param name="scope">搜索的文件访问作用域。</param>
/// <param name="access">路径准入规则，null 表示不限制。</param>
public sealed class FileSearch(IFileScope scope, ToolFilePathAccess? access = null) : IFileSearch
{
    private readonly IFileScope _scope = scope;
    private readonly FileCandidates _candidates = new(scope, access);

    /// <summary>建立查找模式后按路径范围、名称筛选与文本搜索，展示内容累计到预算或出现次数达到上限后停止收集。单个文件读取失败跳过。</summary>
    /// <param name="selection">路径范围与名称筛选。</param>
    /// <param name="query">查找条件。</param>
    /// <param name="options">收集策略。</param>
    public ErrorOr<TextSearchResult> Search(
        FileSelection selection,
        TextQuery query,
        TextSearchOptions options)
    {
        if (options.CharacterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        if (options.OccurrenceLimit < 1)
        {
            return ToolErrors.Argument("出现次数上限必须大于 0。");
        }

        ErrorOr<ITextPattern> pattern = query.CreatePattern();
        if (pattern.IsError)
        {
            return pattern.ErrorsOrEmptyList;
        }

        ErrorOr<IReadOnlyList<ResolvedPath>> candidates = _candidates.Expand(selection);
        if (candidates.IsError)
        {
            return candidates.ErrorsOrEmptyList;
        }

        List<TextSearchMatch> matches = [];
        int scannedFiles = 0;
        int characters = 0;
        int occurrences = 0;

        foreach (ResolvedPath file in candidates.Value)
        {
            if (characters >= options.CharacterBudget || occurrences >= options.OccurrenceLimit)
            {
                break;
            }

            scannedFiles++;
            SearchFile(file, pattern.Value, options, matches, ref characters, ref occurrences);
        }

        return new TextSearchResult(
            matches,
            scannedFiles,
            occurrences,
            characters >= options.CharacterBudget);
    }

    /// <summary>读取一个文件中的匹配，展示内容累计到预算或出现次数达到上限时停止。二进制文件、无法解码的文件与读取失败的文件不收集。</summary>
    private void SearchFile(
        ResolvedPath file,
        ITextPattern pattern,
        TextSearchOptions options,
        List<TextSearchMatch> matches,
        ref int characters,
        ref int occurrences)
    {
        try
        {
            ErrorOr<IResolvedFile> opened = _scope.File(PathArgument.FromResolved(file));
            if (opened.IsError)
            {
                return;
            }

            ErrorOr<TextFileContent> content = TextFileContent.Read(opened.Value);
            if (content.IsError)
            {
                return;
            }

            TextFileContent text = content.Value;
            foreach (TextMatch found in pattern.Enumerate(text.Original))
            {
                if (occurrences >= options.OccurrenceLimit)
                {
                    break;
                }

                occurrences++;
                TextSearchMatch match = Create(file, text, found, options.IncludeText);
                matches.Add(match);
                characters += MatchCharacters(match);
                if (options.FirstPerFile
                    || characters >= options.CharacterBudget
                    || occurrences >= options.OccurrenceLimit)
                {
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 读取失败的文件跳过
        }
    }

    /// <summary>把原文匹配范围转换为搜索结果，按选项决定是否返回匹配内容与完整长度。</summary>
    private static TextSearchMatch Create(
        ResolvedPath file,
        TextFileContent content,
        TextMatch found,
        bool includeText)
    {
        TextFilePosition start = content.Position(found.Index);
        TextFilePosition end = content.Position(found.Index + found.Length);
        if (!includeText)
        {
            return new TextSearchMatch(
                file.Value,
                start.Line,
                start.Offset,
                end.Line,
                end.Offset,
                null,
                null,
                null);
        }

        bool truncated = found.Length > TextSearchMatch.DisplayLimit;
        int sliceLength = truncated
            ? Math.Min(found.Length, TextSearchMatch.DisplayLimit + 1)
            : found.Length;
        string raw = content.OriginalSlice(found.Index, sliceLength);
        string text = truncated ? TextPrefix.Take(raw, TextSearchMatch.DisplayLimit) : raw;

        return new TextSearchMatch(
            file.Value,
            start.Line,
            start.Offset,
            end.Line,
            end.Offset,
            text,
            found.Length,
            truncated);
    }

    /// <summary>一个匹配占用的展示字符数：位置开销与已返回的匹配内容长度。</summary>
    private static int MatchCharacters(TextSearchMatch match)
    {
        int lineWidth = match.Line.ToString(CultureInfo.InvariantCulture).Length;
        int endLineWidth = match.EndLine.ToString(CultureInfo.InvariantCulture).Length;

        return 2 + lineWidth + endLineWidth + (match.Text?.Length ?? 0);
    }
}
