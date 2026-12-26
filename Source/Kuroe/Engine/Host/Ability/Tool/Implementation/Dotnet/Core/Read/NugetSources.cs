using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet.Read;

/// <summary>列出包源的命令定义。</summary>
internal static class NugetSources
{
    /// <summary>函数定义与模板：dotnet nuget list source，无参数。</summary>
    internal static CommandToolDefinition Definition { get; } = new(
        new ToolPath("dotnet/read/NugetSources"),
        "列出配置的 NuGet 包源，命令在路径基准目录执行，读到该目录及其上级的 NuGet 配置。",
        [],
        [new("dotnet", null), new("nuget", null), new("list", null), new("source", null)]);
}
