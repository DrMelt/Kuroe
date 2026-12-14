using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Write;

/// <summary>按代码风格整理源码的命令定义。</summary>
internal static class Format
{
    /// <summary>参数名：要整理的项目、解决方案或目录。</summary>
    private const string Project = "project";

    /// <summary>参数名：诊断严重级别。</summary>
    private const string Severity = "severity";

    /// <summary>函数定义与模板：dotnet format {project} [--severity {severity}]。</summary>
    internal static readonly CommandToolDefinition Definition = new(
        new ToolPath("dotnet/write/Format"),
        "按项目里的代码风格设置整理源码。",
        [
            CommandToolParameter.Path(new ToolName(Project), "项目、解决方案或目录路径，缺省在路径基准目录里查找"),
            CommandToolParameter.Text(new ToolName(Severity), "诊断严重级别，可选 info、warn、error，缺省用 dotnet 的缺省级别"),
        ],
        [
            new("dotnet", null),
            new("format", null),
            new("{project}", null),
            new("--severity", CommandToolPresenceCondition.Given(new ToolName(Severity))),
            new("{severity}", null),
        ],
        TimeoutSeconds: 600,
        OutputLimit: 8000);
}
