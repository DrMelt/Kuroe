using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Write;

/// <summary>添加包引用的命令定义。</summary>
internal static class AddPackage
{
    /// <summary>参数名：要改动的项目、解决方案或目录。</summary>
    private const string Project = "project";

    /// <summary>参数名：包名。</summary>
    private const string Package = "package";

    /// <summary>参数名：包版本。</summary>
    private const string Version = "version";

    /// <summary>函数定义与模板：dotnet add {project} package {package} [--version {version}]。</summary>
    internal static readonly CommandToolDefinition Definition = new(
        new ToolPath("dotnet/write/AddPackage"),
        "给项目添加包引用。",
        [
            CommandToolParameter.Path(new ToolName(Project), "项目、解决方案或目录路径，缺省在路径基准目录里查找"),
            CommandToolParameter.Text(new ToolName(Package), "要添加的包名", required: true),
            CommandToolParameter.Text(new ToolName(Version), "包版本号，缺省用可用的最新稳定版"),
        ],
        [
            new("dotnet", null),
            new("add", null),
            new("{project}", null),
            new("package", null),
            new("{package}", null),
            new("--version", CommandToolPresenceCondition.Given(new ToolName(Version))),
            new("{version}", null),
        ],
        TimeoutSeconds: 300);
}
