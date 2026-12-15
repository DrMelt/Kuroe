using Kuroe.Host.Ability.Tool.Implementation.Command;
using Kuroe.Host.Ability.Tool.Surface;

namespace Kuroe.Host.Ability.Tool.Implementation.Dotnet;

/// <summary>dotnet 工具源：装配期提供定义，运行期按执行绑定创建本轮可用的命令函数。</summary>
/// <remarks>用工作区根建立 dotnet 工具源。</remarks>
public sealed class DotnetToolSource(string workspaceRoot) : ToolSource(Entries(workspaceRoot))
{

    /// <summary>按工作区根建立全部 dotnet 工具条目。</summary>
    private static IReadOnlyList<ToolEntry> Entries(string workspaceRoot) =>
    [
        .. DotnetTools.Definitions.Select(definition =>
            new ToolEntry(definition.Definition, (binding, _) => new CommandTool(definition, binding, workspaceRoot).Function)),
    ];
}
