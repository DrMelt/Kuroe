using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Host.Ability.Runner.File;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.Ability.Node.File;

/// <summary>文件节点的执行器能力：类型声明本身就是执行参数。</summary>
public static class FileNodeExecution
{
    /// <summary>按类型实例建立读取执行器绑定。</summary>
    public static IExecutionBinder? BindRead(
        INodeType type,
        IExecutionRunnerFactory runnerFactory) =>
        type is FileReadNodeType node
            ? Bind(FileExecutionReports.ReadExecutor, node.Parameters, runnerFactory, "文件读取节点缺少 Path 声明，无法建立执行器。")
            : null;

    /// <summary>按类型实例建立写入执行器绑定。</summary>
    public static IExecutionBinder? BindWrite(
        INodeType type,
        IExecutionRunnerFactory runnerFactory) =>
        type is FileWriteNodeType node
            ? Bind(FileExecutionReports.WriteExecutor, node.Parameters, runnerFactory, "文件写入节点缺少 Path 声明，无法建立执行器。")
            : null;

    private static ExecutionBinder Bind(
        ExecutorIdentity executor,
        FileExecutionParameters? parameters,
        IExecutionRunnerFactory runnerFactory,
        string reason) =>
        new(executor, runnerFactory, _ => parameters is { } value
            ? (ErrorOr<IExecutionParameters>)value
            : Error.Validation(FlowErrorCodes.FlowComposition, reason));
}