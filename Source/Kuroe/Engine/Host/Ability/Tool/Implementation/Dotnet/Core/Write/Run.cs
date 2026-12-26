using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Write;

/// <summary>运行项目的命令定义。</summary>
internal static class Run
{
    /// <summary>参数名：要运行的项目或目录。</summary>
    private const string Project = "project";

    /// <summary>参数名：传给应用的参数列表。</summary>
    private const string Arguments = "arguments";

    /// <summary>函数定义与模板：dotnet run [--project {project}] [-- {arguments}]。</summary>
    internal static CommandToolDefinition Definition { get; } = new(
        new ToolPath("dotnet/write/Run"),
        "运行项目；应用参数写在 -- 之后，应用在超时前不结束会被终止。不建议用于无法停止的程序和交互程序。",
        [
            CommandToolParameter.Path(new ToolName(Project), "项目或目录路径，缺省在路径基准目录里查找"),
            CommandToolParameter.TextList(new ToolName(Arguments), "传给应用的参数列表，写在 -- 之后，缺省不给参数", allowLeadingDash: true)
        ],
        [
        new("dotnet", null),
        new("run", null),
        new("--project", CommandToolPresenceCondition.Given(new ToolName(Project))),
        new("{project}", null),
        new("--", CommandToolPresenceCondition.Given(new ToolName(Arguments))),
        new("{arguments}", null)
        ],
        TimeoutSeconds: 600,
        OutputLimit: 8000);
}
