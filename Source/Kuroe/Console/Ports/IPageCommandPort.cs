using Kuroe.Console.Navigation;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Ports;

/// <summary>页命令的执行端口：页面循环把所在页面路径、命中的命令标识、命令作用的规范对象主体、
/// 该页正展示的任务快照、执行快照与页面表单的可编辑字段取值交给它，执行完返回去向，页面循环据此重载、
/// 返回或进入目标页。容器不解释命令含义。</summary>
internal interface IPageCommandPort
{
    /// <summary>执行一次页命令。</summary>
    /// <param name="page">命令所在页面的层级路径。</param>
    /// <param name="command">命中的命令标识。</param>
    /// <param name="task">该页正展示的任务快照，没有时为空。</param>
    /// <param name="execution">该页正展示的执行快照，没有时为空。</param>
    /// <param name="subject">命令作用的规范对象标识，没有对象主体时为空。</param>
    /// <param name="text">命令附带的用户输入，没有内联输入时为空。</param>
    /// <param name="values">页面表单的可编辑字段取值，按字段声明顺序，当前页没有表单时为空。</param>
    PageCommandOutcome Execute(
        PagePath page,
        PageCommandKind command,
        TaskSnapshot? task,
        ExecutionSnapshot? execution,
        string? subject = null,
        string? text = null,
        IReadOnlyList<string>? values = null);
}