using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Read;

/// <summary>列出项目包引用的命令定义。</summary>
internal static class ListPackages
{
    /// <summary>参数名：要查看的项目、解决方案或目录。</summary>
    private const string Project = "project";

    /// <summary>参数名：只列出有新版本的包。</summary>
    private const string Outdated = "outdated";

    /// <summary>函数定义与模板：dotnet list {project} package [--outdated]。</summary>
    internal static readonly CommandToolDefinition Definition = new(
        new ToolPath("dotnet/read/ListPackages"),
        "列出项目的顶层包引用。",
        [
            CommandToolParameter.Path(new ToolName(Project), "项目、解决方案或目录路径，缺省在路径基准目录里查找"),
            CommandToolParameter.Flag(new ToolName(Outdated), "只列出有新版本的包，布尔，缺省为假", defaultFlag: false),
        ],
        [new("dotnet", null), new("list", null), new("{project}", null), new("package", null), new("--outdated", CommandToolFlagCondition.IsTrue(new ToolName(Outdated)))],
        TimeoutSeconds: 300);
}
