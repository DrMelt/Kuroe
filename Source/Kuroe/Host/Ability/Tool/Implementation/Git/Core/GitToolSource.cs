using Kuroe.Host.Ability.Tool.Implementation.Command;
using Kuroe.Host.Ability.Tool.Surface;

namespace Kuroe.Host.Ability.Tool.Implementation.Git;

/// <summary>git 工具源：装配期提供定义，运行期按执行绑定创建本轮可用的命令函数。</summary>
/// <remarks>用工作区根建立 git 工具源。</remarks>
public sealed class GitToolSource(string workspaceRoot) : ToolSource(Entries(workspaceRoot))
{

    /// <summary>按工作区根建立全部 git 工具条目。</summary>
    private static IReadOnlyList<ToolEntry> Entries(string workspaceRoot) =>
    [
        .. GitTools.Definitions.Select(definition =>
            new ToolEntry(definition.Definition, (binding, _) => new CommandTool(definition, binding, workspaceRoot).Function)),
    ];
}
