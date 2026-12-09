using System.Text;

using ErrorOr;
using Kuroe.Host.Platform;
using Files.Shared;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Ability.Tool.Implementation.File.Output;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>在路径基准目录内多个文本文件中按字面文本或正则表达式批量替换的工具。路径解析后必须落回工作路径内，逐文件保留编码、BOM 与换行风格。</summary>
public sealed class ReplaceTextTool : ITool
{
    private const string Paths = "paths";
    private const string Pattern = "pattern";
    private const string Replacement = "replacement";
    private const string Include = "include";
    private const string Exclude = "exclude";
    private const string Regex = "regex";
    private const string DryRun = "dryRun";
    private const string EncodingName = "encoding";

    private readonly IFileScope _scope;
    private readonly IFileReplacer _replacer;

    /// <summary>在多个文本文件中按字面文本或正则表达式批量替换。</summary>
    public static ToolDefinition Definition { get; } = new(
        new ToolPath("file/write/ReplaceText"),
        "在指定目录或文件内的文本文件中，按字面文本或正则表达式批量替换。每个文件替换全部不重叠匹配，正则模式的替换文本支持 $1 与 ${name} 分组引用，正则作用于归一换行后的整段文件内容，保留原文件的编码、BOM 与换行风格，跳过二进制文件。名称筛选只匹配文件名或目录名，* 匹配任意字符，? 匹配一个字符，区分大小写。包含模式只筛选文件，排除模式命中目录时整棵子树不再进入。",
        [
            new ToolParameter(new ToolName(Paths), "相对路径基准目录的目录或文件路径列表，目录递归展开", Required: true, List: true, Path: true, PathAccess: FileTools.PathAccess),
            new ToolParameter(new ToolName(Pattern), $"要查找的文本，{Regex} 为假时按字面文本解释，为真时按 .NET 正则解释，空拒绝", Required: true),
            new ToolParameter(new ToolName(Replacement), $"替换后的文本，可为空用于删除；{Regex} 为真时按 .NET 替换模板解释分组引用", Required: true),
            new ToolParameter(new ToolName(Include), "只包含名称匹配的文件，支持 * 与 ?，区分大小写，省略时不限制", List: true),
            new ToolParameter(new ToolName(Exclude), "排除名称匹配的文件或目录，支持 * 与 ?，区分大小写，目录命中时整棵子树排除", List: true),
            new ToolParameter(new ToolName(Regex), $"{Pattern} 是否按正则表达式解释，布尔，缺省为假", Flag: true),
            new ToolParameter(new ToolName(DryRun), "只报告将发生的替换，不写入文件，布尔，缺省为假", Flag: true),
            new ToolParameter(new ToolName(EncodingName), "写回编码，支持 utf-8、utf-8-bom、utf-16、utf-16be，缺省保留各文件编码；给出时所有写回文件使用该编码"),
        ], [PathVariables.RootName], WorkingPath: "{root}")
    {
        ReturnSchema = FileToolSchemas.Replace,
    };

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
        : this(scope, new FileReplacer(scope, FileTools.PathAccess))
    {
    }

    /// <summary>用已建立的文件访问作用域与批量文本替换建立载体。</summary>
    public ReplaceTextTool(IFileScope scope, IFileReplacer replacer)
    {
        _scope = scope;
        _replacer = replacer;
        Functions = [Definition.BindData(Replace, scope.Paths)];
    }

    /// <summary>按路径范围批量替换文本，错误与拒绝以 ErrorOr 表达。单个文件读写失败写入结果文本，不中断整批。</summary>
    private ErrorOr<ToolPayload> Replace(ToolArguments arguments)
    {
        string? pattern = arguments.Text(new ToolName(Pattern));
        if (pattern is null)
        {
            return ToolErrors.Argument($"缺少参数 {Pattern}。");
        }

        string? replacement = arguments.Text(new ToolName(Replacement));
        if (replacement is null)
        {
            return ToolErrors.Argument($"缺少参数 {Replacement}。");
        }

        ErrorOr<TextQuery> query = TextQuery.Create(
            pattern,
            arguments.Flag(new ToolName(Regex)) == true);
        if (query.IsError)
        {
            return query.ErrorsOrEmptyList;
        }

        ErrorOr<TextReplacement> text = TextReplacement.Create(query.Value, replacement);
        if (text.IsError)
        {
            return text.ErrorsOrEmptyList;
        }

        IReadOnlyList<string> paths = arguments.List(new ToolName(Paths)) ?? [];
        if (paths.Count == 0)
        {
            return ToolErrors.Argument($"缺少参数 {Paths}。");
        }

        ErrorOr<FileSelection> selection = FileSelection.Create(
            paths,
            arguments.List(new ToolName(Include)),
            arguments.List(new ToolName(Exclude)));
        if (selection.IsError)
        {
            return selection.ErrorsOrEmptyList;
        }

        string? encodingName = arguments.Text(new ToolName(EncodingName));
        Encoding? encodingOverride = null;
        if (!string.IsNullOrWhiteSpace(encodingName))
        {
            ErrorOr<Encoding> encoding = FileTools.ParseEncoding(encodingName, EncodingName);
            if (encoding.IsError)
            {
                return encoding.ErrorsOrEmptyList;
            }

            encodingOverride = encoding.Value;
        }

        bool dryRun = arguments.Flag(new ToolName(DryRun)) == true;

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
            totalFiles > ReplaceTextLimit.MaxFiles)
        {
            Summary = new ReplaceReportText(result.Value, paths, dryRun, _scope.Root).ToString(),
        };

        return ToolDataJson.Payload(data, FileToolJson.Default.FileReplaceData);
    }
}