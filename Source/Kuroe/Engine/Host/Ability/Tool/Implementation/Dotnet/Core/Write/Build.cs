using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Write;

/// <summary>编译项目的命令定义。</summary>
internal static class Build
{
    /// <summary>参数名：要编译的项目、解决方案或目录。</summary>
    private const string Project = "project";

    /// <summary>参数名：生成配置。</summary>
    private const string Configuration = "configuration";

    /// <summary>函数定义与模板：dotnet build {project} [--configuration {configuration}] --verbosity quiet --nologo。</summary>
    internal static readonly CommandToolDefinition Definition = new(
        new ToolPath("dotnet/write/Build"),
        "编译项目。",
        [
            CommandToolParameter.Path(new ToolName(Project), "项目、解决方案或目录路径，缺省在路径基准目录里查找"),
            CommandToolParameter.Text(new ToolName(Configuration), "生成配置，如 Debug 或 Release，缺省用项目自身的配置"),
        ],
        [
            new("dotnet", null),
            new("build", null),
            new("{project}", null),
            new("--configuration", CommandToolPresenceCondition.Given(new ToolName(Configuration))),
            new("{configuration}", null),
            new("--verbosity", null),
            new("quiet", null),
            new("--nologo", null),
        ],
        TimeoutSeconds: 600,
        OutputLimit: 8000);
}
