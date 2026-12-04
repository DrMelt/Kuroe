using Kuroe.Console.Navigation;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Ports;

/// <summary>页命令的执行端口：页面循环把所在页面路径、命中的命令标识、命令作用的规范对象主体、
/// 该页正展示的任务快照与执行快照交给它，执行完返回后页面循环重载当前页。容器不解释命令含义。</summary>
internal interface IPageCommandPort
{
    /// <summary>执行一次页命令。</summary>
    /// <param name="page">命令所在页面的层级路径。</param>
    /// <param name="command">命中的命令标识。</param>
    /// <param name="task">该页正展示的任务快照，没有时为空。</param>
    /// <param name="execution">该页正展示的执行快照，没有时为空。</param>
    /// <param name="subject">命令作用的规范对象标识，没有对象主体时为空。</param>
    /// <param name="text">命令附带的用户输入，没有内联输入时为空。</param>
    void Execute(
        PagePath page,
        PageCommandKind command,
        TaskSnapshot? task,
        ExecutionSnapshot? execution,
        string? subject = null,
        string? text = null);
}