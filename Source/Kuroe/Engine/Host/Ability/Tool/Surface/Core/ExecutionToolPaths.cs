using Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Host.Ability.Tool.Surface;

/// <summary>执行工具路径的组合：声明的白名单，加按需交回输出端口附上的交回能力，所有执行都有的上报、查看与状态查询通道，以及宿主声明的附加路径。</summary>
public static class ExecutionToolPaths
{
    /// <summary>按声明的工具路径、本次执行的输出端口与宿主附加路径给出可用工具路径。</summary>
    public static IReadOnlyList<ToolPath> For(
        IEnumerable<ToolPath> declared,
        IReadOnlyList<ExecutionOutputPort> outputs,
        IEnumerable<ToolPath> added)
    {
        List<ToolPath> paths = [.. declared];
        if (outputs.Any(port => port.Required))
        {
            paths.Add(new ToolPath(ContractToolPaths.Port));
        }

        paths.Add(new ToolPath(ContractToolPaths.CannotComplete));
        paths.Add(new ToolPath(ContractToolPaths.WithdrawCannotComplete));
        paths.Add(new ToolPath(ContractToolPaths.Status));
        paths.AddRange(added);

        return paths;
    }

    /// <summary>按声明的工具路径原文、本次执行的输出端口与宿主附加路径给出可用工具路径。</summary>
    public static IReadOnlyList<ToolPath> For(
        IReadOnlyList<string> declared,
        IReadOnlyList<ExecutionOutputPort> outputs,
        IEnumerable<ToolPath> added) =>
        For(declared.Select(path => new ToolPath(path)), outputs, added);
}