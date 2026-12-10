using System.Text;
using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Platform;


namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>在路径基准目录内多个文本文件中按字面文本或正则表达式批量替换的工具。路径解析后必须落回工作路径内，逐文件保留编码、BOM 与换行风格。</summary>
public sealed class ReplaceTextTool : ITool
{
    private const string Paths = "paths";
    private const string EncodingName = "encoding";

    private readonly IFileReplacer _replacer;

    /// <summary>在多个文本文件中按字面文本或正则表达式批量替换。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/write/ReplaceText"),
        "在指定目录或文件内的文本文件中，按字面文本或正则表达式批量替换。每个文件替换全部不重叠匹配，正则模式的替换文本支持 $1 与 ${name} 分组引用，正则作用于归一换行后的整段文件内容，保留原文件的编码、BOM 与换行风格，跳过二进制文件。名称筛选只匹配文件名或目录名，* 匹配任意字符，? 匹配一个字符，区分大小写。包含模式只筛选文件，排除模式命中目录时整棵子树不再进入。",
        ToolInputSchema.FromType(FileToolJson.Default.ReplaceTextInput),
        FileToolJson.Default.FileReplaceData,
        variables: [PathVariables.RootName],
        workingPath: "{root}");

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public ReplaceTextTool(string baseDirectory, IWorkspaceFiles files)
        : this(ToolBinding.Root(baseDirectory), Definition, files)
    {
    }

    /// <summary>用执行绑定、工具定义与文件访问实现建立载体，工作路径与路径变量按定义解析。</summary>
    public ReplaceTextTool(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, definition, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立载体，替换使用该作用域内的批量文本替换。</summary>
    private ReplaceTextTool(FileScope scope)
        : this(new FileReplacer(scope, FileTools.PathAccess))
    {
    }

    /// <summary>用已建立的文件访问作用域与批量文本替换建立载体。</summary>
    public ReplaceTextTool(IFileReplacer replacer)
    {
        _replacer = replacer;
        Functions = [Definition.BindData(FileToolJson.Default.ReplaceTextInput, Replace)];
    }

    /// <summary>按路径范围批量替换文本，错误与拒绝以 ErrorOr 表达。单个文件读写失败写入结果文本，不中断整批。</summary>
    private ErrorOr<ToolPayload> Replace(ReplaceTextInput input)
    {
        if (input.Paths.Count == 0)
        {
            return ToolErrors.Argument("缺少参数 paths。");
        }

        if (FileToolArguments.ValidatePaths(Paths, input.Paths) is { } invalidPath)
        {
            return invalidPath;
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
            return selection.ErrorsOrEmptyList;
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
            [
                .. result.Value.Files
                    .Take(ReplaceTextLimit.MaxFiles)
                    .Select(file => new FileReplaceFileData(
                        file.File,
                        file.Replacements,
                        file.Lines,
                        file.Error)),
            ],
            result.Value.ScannedFiles,
            result.Value.ChangedFiles,
            result.Value.Replacements,
            dryRun,
            totalFiles,
            totalFiles > ReplaceTextLimit.MaxFiles);

        return ToolDataJson.Payload(data, FileToolJson.Default.FileReplaceData);
    }
}
