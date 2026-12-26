using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Git.Write;

/// <summary>提交改动的命令定义。</summary>
internal static class Commit
{
    /// <summary>参数名：提交说明。</summary>
    private const string Message = "message";

    /// <summary>参数名：限定提交的路径列表。</summary>
    private const string Paths = "paths";

    /// <summary>参数名：排除的路径列表。</summary>
    private const string ExcludePaths = "excludePaths";

    /// <summary>函数定义与模板：git commit -m {message} [-- {paths}] [:(exclude){excludePaths}]。</summary>
    internal static CommandToolDefinition Definition { get; } = new(
        new ToolPath("git/write/Commit"),
        "把暂存区的改动提交；给 paths 时只提交这些路径的改动，可再排除部分路径。",
        [
            CommandToolParameter.Text(new ToolName(Message), "提交说明", required: true, allowLeadingDash: true),
            CommandToolParameter.PathList(new ToolName(Paths), "只提交这些路径的改动，缺省提交暂存区的全部改动"),
            CommandToolParameter.PathList(new ToolName(ExcludePaths), "排除的文件或目录路径列表，只在给出 paths 时生效"),
        ],
        [
            new("git", null),
            new("commit", null),
            new("-m", CommandToolPresenceCondition.Given(new ToolName(Message))),
            new("{message}", null),
            new("--", CommandToolPresenceCondition.Given(new ToolName(Paths))),
            new("{paths}", null),
            new(":(exclude){excludePaths}", CommandToolPresenceCondition.Given(new ToolName(Paths))),
        ]);
}
