
using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Output;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Ability.Tool.Implementation.File.Output;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>在路径基准目录内按字面文本或正则表达式搜索文件内容的工具。路径解析后必须落回工作路径内。</summary>
public sealed class SearchTextTool
{
    /// <summary>判定不唯一需要观察到的出现次数，第二次出现即停止文件内容扫描。</summary>
    private const int DuplicateThreshold = 2;

    private const string Unique = "unique";
    private const string FirstPerFile = "firstPerFile";

    private readonly IFileScope _scope;
    private readonly IFileSearch _search;

    /// <summary>在路径范围内按字面文本或正则表达式搜索文件内容。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/read/SearchText"),
        "在路径基准目录内按字面文本或正则表达式搜索文件内容，返回匹配的起止行号与行内偏移。匹配在原文上进行，换行符按普通字符参与匹配，不归一模式或文件内容。正则使用 .NET 默认锚点与点号语义，零宽匹配计入出现次数，不支持环视、反向引用、原子组、条件构造、\\G 与平衡组。递归搜索跳过工作路径下的 .kuroe 与 .git，跳过二进制文件。每个匹配单独返回，默认不返回匹配内容与长度；includeText 为真时返回原文匹配内容与完整长度，内容最多 1000 个字符，截断时不添加省略号。展示位置与内容累计超过 8000 字符时停止收集。名称筛选只匹配文件名或目录名，* 匹配任意字符，? 匹配一个字符，区分大小写。包含模式只筛选文件，排除模式命中目录时整棵子树不再进入。",
        ToolInputSchema.FromType(FileToolJson.Default.SearchTextInput),
        FileToolJson.Default.FileSearchData,
        variables: [PathVariables.RootName]);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用工作目录与文件访问实现建立工具。</summary>
    public SearchTextTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立工具，工作路径与路径变量按文件工具实现解析。</summary>
    public SearchTextTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立工具，搜索使用该作用域内的文本搜索。</summary>
    private SearchTextTool(FileScope scope)
        : this(scope, new FileSearch(scope, FileTools.PathAccess))
    {
    }

    /// <summary>用已建立的文件访问作用域与文本搜索建立工具。</summary>
    public SearchTextTool(IFileScope scope, IFileSearch search)
    {
        _scope = scope;
        _search = search;
        Function = Definition.BindData(FileToolJson.Default.SearchTextInput, Search);
    }

    /// <summary>按路径范围、名称筛选与文本搜索，错误与拒绝以 ErrorOr 表达。unique 为真时要求恰好出现 1 次。</summary>
    private ErrorOr<ToolPayload> Search(SearchTextInput input)
    {
        bool unique = input.Unique;
        bool firstPerFile = input.FirstPerFile;
        if (ToolArgumentRules.Exclusive((Unique, unique), (FirstPerFile, firstPerFile)) is { } conflict)
        {
            return conflict;
        }

        ErrorOr<TextQuery> query = TextQuery.Create(input.Pattern, input.Regex);
        if (query.IsError)
        {
            return query.ErrorsOrEmptyList;
        }

        ErrorOr<FileSelection> selection = FileSelection.Create(
            input.Paths,
            input.Include,
            input.Exclude);
        if (selection.IsError)
        {
            return ToolErrors.Argument(selection.FirstError.Description);
        }

        IReadOnlyList<PathArgument> paths = selection.Value.Paths;
        string scope = Scope(paths);

        TextSearchOptions options = unique
            ? new TextSearchOptions(
                CharacterBudget: int.MaxValue,
                OccurrenceLimit: DuplicateThreshold,
                IncludeText: input.IncludeText)
            : new TextSearchOptions(
                CharacterBudget: TextOutputLimit.Characters,
                OccurrenceLimit: int.MaxValue,
                FirstPerFile: firstPerFile,
                IncludeText: input.IncludeText);

        ErrorOr<TextSearchResult> result = _search.Search(selection.Value, query.Value, options);
        if (result.IsError)
        {
            return result.ErrorsOrEmptyList;
        }

        if (unique)
        {
            if (result.Value.ScannedFiles == 0)
            {
                return ToolErrors.Argument(NoSearchableFiles(scope));
            }

            if (result.Value.Occurrences == 0)
            {
                return ToolErrors.Argument(NoUniqueMatch(query.Value, scope));
            }

            if (result.Value.Occurrences > 1)
            {
                return ToolErrors.Argument(Duplicate(result.Value, query.Value, scope));
            }
        }

        FileSearchData data = new(
            _scope.Root.Value,
            [
                .. result.Value.Matches.Select(match => new FileSearchMatchData(
                    _scope.RelativePath(match.File),
                    match.Line,
                    match.Offset,
                    match.EndLine,
                    match.EndOffset,
                    match.Text,
                    match.Length,
                    match.Truncated)),
            ],
            result.Value.ScannedFiles,
            result.Value.Occurrences,
            result.Value.Truncated || result.Value.Matches.Any(match => match.Truncated == true));

        return ToolDataJson.Payload(data, FileToolJson.Default.FileSearchData);
    }

    /// <summary>搜索范围的展示文本，省略路径时取路径基准。</summary>
    private string Scope(IReadOnlyList<PathArgument> paths) =>
        paths.Count == 0
            ? _scope.Display(PathArgument.Root)
            : string.Join('、', paths.Select(path => path.Value));

    /// <summary>范围内没有可搜索文件时的文本。</summary>
    private static string NoSearchableFiles(string scope) => $"在 {scope} 中没有可搜索的文件。";

    /// <summary>唯一性校验失败的交回文本，列出已定位的匹配。</summary>
    private string Duplicate(TextSearchResult result, TextQuery query, string scope)
    {
        string header = $"在 {scope} 中 {query.Pattern} 至少出现 {result.Occurrences} 处，不是唯一匹配：";
        return new SearchMatchListText(result.Matches, header, _scope.Root).ToString();
    }

    /// <summary>唯一匹配要求出现 1 次但没有出现时的交回文本。</summary>
    private static string NoUniqueMatch(TextQuery query, string scope) =>
        $"在 {scope} 中 {query.Pattern} 出现 0 次，不是唯一匹配。";
}
