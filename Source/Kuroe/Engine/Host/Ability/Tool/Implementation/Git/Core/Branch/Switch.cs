using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Git.Branch;

/// <summary>切换分支的命令定义。</summary>
internal static class Switch
{
    /// <summary>参数名：分支名。</summary>
    private const string Branch = "branch";

    /// <summary>参数名：是否新建分支。</summary>
    private const string Create = "create";

    /// <summary>函数定义与模板：git switch [-c] {branch}。</summary>
    internal static CommandToolDefinition Definition { get; } = new(
        new ToolPath("git/branch/Switch"),
        "切到指定分支。",
        [
            CommandToolParameter.Text(new ToolName(Branch), "要切换到的分支名", required: true),
            CommandToolParameter.Flag(new ToolName(Create), "新建分支并切过去，布尔，缺省为假", defaultFlag: false),
        ],
        [new("git", null), new("switch", null), new("-c", CommandToolFlagCondition.IsTrue(new ToolName(Create))), new("{branch}", null)]);
}
