using System.Text;
using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Platform;


namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>在路径基准目录内多个文本文件中按字面文本或正则表达式批量替换的工具。路径解析后必须落回工作路径内，逐文件保留编码与 BOM，未匹配内容保持原样。</summary>
public sealed class ReplaceTextTool
{
    private const string EncodingName = "encoding";

    private readonly IFileScope _scope;
    private readonly IFileReplacer _replacer;

    /// <summary>在多个文本文件中按字面文本或正则表达式批量替换。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/write/ReplaceText"),
        $"在指定目录或文件内的文本文件中，按字面文本或正则表达式批量替换。每个文件替换全部不重叠匹配，正则模式的替换文本支持 $1 与 ${{name}} 分组引用，匹配在原文上进行，pattern 与 replacement 不归一换行，replacement 原样写入，未匹配内容保持原样，保留原文件的编码与 BOM，跳过二进制文件。名称筛选只匹配文件名或目录名，* 匹配任意字符，? 匹配一个字符，区分大小写。包含模式只筛选文件，排除模式命中目录时整棵子树不再进入。逐文件结果最多返回 {ReplaceTextLimit.MaxFiles} 个文件，每个文件的匹配行号最多返回 {ReplaceTextLimit.MaxLinesPerFile} 个。",
        ToolInputSchema.FromType(FileToolJson.Default.ReplaceTextInput),
        FileToolJson.Default.FileReplaceData,
        variables: [PathVariables.RootName]);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用工作目录与文件访问实现建立工具。</summary>
    public ReplaceTextTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立工具，工作路径与路径变量按文件工具实现解析。</summary>
    public ReplaceTextTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立工具，替换使用该作用域内的批量文本替换。</summary>
    private ReplaceTextTool(FileScope scope)
        : this(scope, new FileReplacer(scope, FileTools.PathAccess))
    {
    }

    /// <summary>用已建立的文件访问作用域与批量文本替换建立工具。</summary>
    public ReplaceTextTool(IFileScope scope, IFileReplacer replacer)
    {
        _scope = scope;
        _replacer = replacer;
        Function = ToolFunction.Bind(Definition, FileToolJson.Default.ReplaceTextInput, Replace);
    }

    /// <summary>按路径范围批量替换文本，错误与拒绝以 ErrorOr 表达。单个文件读写失败写入结果文本，不中断整批。</summary>
    private ErrorOr<ToolPayload> Replace(ReplaceTextInput input)
    {
        if (input.Paths.Count == 0)
        {
            return ToolErrors.Argument("缺少参数 paths。");
        }

        ErrorOr<TextQuery> query = TextQuery.Create(input.Pattern, input.Regex);
        if (query.IsError)
        {
            return query.ErrorsOrEmptyList;
        }

        ErrorOr<TextReplacement> text = TextReplacement.Create(query.Value, input.Replacement);
        if (text.IsError)
        {
            return text.ErrorsOrEmptyList;
        }

        ErrorOr<FileSelection> selection = FileSelection.Create(
            input.Paths,
            input.Include,
            input.Exclude);
        if (selection.IsError)
        {
            return ToolErrors.Argument(selection.FirstError.Description);
        }

        Encoding? encodingOverride = null;
        if (!string.IsNullOrWhiteSpace(input.Encoding))
        {
            ErrorOr<Encoding> encoding = FileTools.ParseEncoding(input.Encoding, EncodingName);
            if (encoding.IsError)
            {
                return encoding.ErrorsOrEmptyList;
            }

            encodingOverride = encoding.Value;
        }



        bool dryRun = input.DryRun;

        ErrorOr<TextReplaceResult> result = _replacer.Replace(selection.Value, text.Value, dryRun, encodingOverride);
        if (result.IsError)
        {
            return result.ErrorsOrEmptyList;
        }

        int totalFiles = result.Value.Files.Count;
        FileReplaceData data = new(
            _scope.Root.Value,
            [
                .. result.Value.Files
                    .Take(ReplaceTextLimit.MaxFiles)
                    .Select(FileResult),
            ],
            result.Value.ScannedFiles,
            result.Value.ChangedFiles,
            result.Value.Replacements,
            dryRun,
            totalFiles,
            totalFiles > ReplaceTextLimit.MaxFiles);

        return ToolDataJson.Payload(data, FileToolJson.Default.FileReplaceData);
    }

    /// <summary>一个文件的替换结果，匹配行号按单文件上限截断。</summary>
    private FileReplaceFileData FileResult(TextReplaceFile file)
    {
        bool linesTruncated = file.Lines.Count > ReplaceTextLimit.MaxLinesPerFile;

        return new FileReplaceFileData(
            _scope.RelativePath(file.File),
            file.Replacements,
            linesTruncated
                ? [.. file.Lines.Take(ReplaceTextLimit.MaxLinesPerFile)]
                : file.Lines,
            file.Lines.Count,
            linesTruncated,
            file.Error);
    }
}
