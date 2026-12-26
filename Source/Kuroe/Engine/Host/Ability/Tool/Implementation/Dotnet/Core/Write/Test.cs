using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Write;

/// <summary>运行测试的命令定义。</summary>
internal static class Test
{
    /// <summary>参数名：测试所在的项目、解决方案或目录。</summary>
    private const string Project = "project";

    /// <summary>参数名：测试筛选表达式。</summary>
    private const string Filter = "filter";

    /// <summary>函数定义与模板：dotnet test {project} [--filter {filter}] --verbosity quiet。</summary>
    internal static CommandToolDefinition Definition { get; } = new(
        new ToolPath("dotnet/write/Test"),
        "运行测试。",
        [
            CommandToolParameter.Path(new ToolName(Project), "项目、解决方案或目录路径，缺省在路径基准目录里查找"),
            CommandToolParameter.Text(new ToolName(Filter), "测试筛选表达式，如 FullyQualifiedName~Kuroe，缺省运行全部测试"),
        ],
        [
            new("dotnet", null),
            new("test", null),
            new("{project}", null),
            new("--filter", CommandToolPresenceCondition.Given(new ToolName(Filter))),
            new("{filter}", null),
            new("--verbosity", null),
            new("quiet", null),
        ],
        TimeoutSeconds: 600,
        OutputLimit: 8000);
}
