using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Git.Write;

/// <summary>还原路径改动的命令定义。</summary>
internal static class Restore
{
    /// <summary>参数名：把路径移出暂存区而不是丢弃工作树的改动。</summary>
    private const string Staged = "staged";

    /// <summary>参数名：要还原的路径列表。</summary>
    private const string Paths = "paths";

    /// <summary>参数名：排除的路径列表。</summary>
    private const string ExcludePaths = "excludePaths";

    /// <summary>函数定义与模板：git restore [--staged] -- {paths} [:(exclude){excludePaths}]。</summary>
    internal static readonly CommandToolDefinition Definition = new(
        new ToolPath("git/write/Restore"),
        "丢弃指定路径的改动，缺省丢弃工作树的改动；可排除部分路径。",
        [
            CommandToolParameter.Flag(new ToolName(Staged), "把路径移出暂存区而不是丢弃工作树的改动，布尔，缺省为假", defaultFlag: false),
            CommandToolParameter.PathList(new ToolName(Paths), "要还原的文件或目录路径列表", required: true),
            CommandToolParameter.PathList(new ToolName(ExcludePaths), "排除的文件或目录路径列表，缺省不排除"),
        ],
        [
            new("git", null),
            new("restore", null),
            new("--staged", CommandToolFlagCondition.IsTrue(new ToolName(Staged))),
            new("--", null),
            new("{paths}", null),
            new(":(exclude){excludePaths}", null),
        ]);
}
