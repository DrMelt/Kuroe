using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Write;

/// <summary>还原依赖的命令定义。</summary>
internal static class Restore
{
    /// <summary>参数名：要还原的项目、解决方案或目录。</summary>
    private const string Project = "project";

    /// <summary>函数定义与模板：dotnet restore {project} --nologo。</summary>
    internal static readonly CommandToolDefinition Definition = new(
        new ToolPath("dotnet/write/Restore"),
        "还原项目的包依赖。",
        [CommandToolParameter.Path(new ToolName(Project), "项目、解决方案或目录路径，缺省在路径基准目录里查找")],
        [new("dotnet", null), new("restore", null), new("{project}", null), new("--nologo", null)],
        TimeoutSeconds: 600);
}
