using System.Globalization;
using System.Text;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Ability.Tool.FileAccess.Shared.FilePaths;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>根目录内的文本搜索：展开目录或文件范围，递归收集候选文件，按名称筛选与查找模式筛选，匹配行文本累计到预算或出现次数达到上限后停止收集。
/// 路径解析与边界沿用文件作用域，递归时跳过路径准入规则命中的目录、名称排除命中的目录与重解析点目录。匹配覆盖整行，展示保留包含命中位置的窗口。</summary>
/// <param name="scope">搜索的文件访问作用域。</param>
/// <param name="access">路径准入规则，null 表示不限制。</param>
public sealed class FileSearch(IFileScope scope, ToolFilePathAccess? access = null) : IFileSearch
{
    private readonly IFileScope _scope = scope;
    private readonly FileCandidates _candidates = new(scope, access);

    /// <summary>建立查找模式后按路径范围、名称筛选与文本搜索，匹配行文本累计到预算或出现次数达到上限后停止收集。单个文件读取失败跳过。</summary>
    /// <param name="selection">路径范围与名称筛选。</param>
    /// <param name="query">查找条件。</param>
    /// <param name="characterBudget">匹配行文本的字符预算，是渲染长度的下界，只限制扫描量，不决定输出是否截断。</param>
    /// <param name="occurrenceLimit">出现次数上限，累计的非重叠出现次数达到该值后停止扫描。</param>
    /// <param name="firstPerFile">每个文件只收集首个匹配行。</param>
    public ErrorOr<TextSearchResult> Search(
        FileSelection selection,
        TextQuery query,
        int characterBudget,
        int occurrenceLimit = int.MaxValue,
        bool firstPerFile = false)
    {
        if (characterBudget < 1)
        {
            return ToolErrors.Argument("字符预算必须大于 0。");
        }

        if (occurrenceLimit < 1)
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
            if (characters >= characterBudget || occurrences >= occurrenceLimit)
            {
                break;
            }

            scannedFiles++;
            SearchFile(file, pattern.Value, matches, ref characters, characterBudget, ref occurrences, occurrenceLimit, firstPerFile);
        }

        return new TextSearchResult(matches, scannedFiles, occurrences, characters >= characterBudget);
    }

    /// <summary>读取一个文件中的匹配，匹配行文本累计到预算或出现次数达到上限时停止。文件为二进制或读取失败时不收集。</summary>
    private void SearchFile(
        ResolvedPath file,
        ITextPattern pattern,
        List<TextSearchMatch> matches,
        ref int characters,
        int characterBudget,
        ref int occurrences,
        int occurrenceLimit,
        bool firstPerFile)
    {
        try
        {
            ErrorOr<IResolvedFile> opened = _scope.File(PathArgument.FromResolved(file));
            if (opened.IsError)
            {
                return;
            }

            if (!TextFileProbe.IsText(opened.Value))
            {
                return;
            }

            using StreamReader reader = new(opened.Value.OpenRead(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            SourceLineCursor cursor = new(reader);
            int lineNumber = 0;
            while (cursor.TryReadLine(out string line, out NewLineStyle? terminator))
            {
                lineNumber++;
                TextMatchSummary found = pattern.Scan(line, occurrenceLimit - occurrences);
                if (found.Index < 0)
                {
                    continue;
                }

                occurrences += found.Occurrences;
                TextSearchMatch match = TextSearchMatch.Create(
                    file.Value,
                    lineNumber,
                    line,
                    terminator?.Value.Length ?? 0,
                    found.Index);
                matches.Add(match);
                characters += match.Text.Length + lineNumber.ToString(CultureInfo.InvariantCulture).Length + 2;
                if (firstPerFile || characters >= characterBudget || occurrences >= occurrenceLimit)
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
}
