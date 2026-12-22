namespace Kuroe.Presentation.Contract;

/// <summary>页命令的执行端口：页面循环把命中的命令标识与命令上下文交给它，上下文携带所在页面路径、
/// 该页正展示的任务与执行快照、命令作用的规范对象主体、内联输入与页面表单取值。执行完返回去向，
/// 页面循环据此重载、返回或进入目标页。容器不解释命令含义。</summary>
public interface IPageCommandPort
{
    /// <summary>执行一次页命令。</summary>
    /// <param name="command">命中的命令标识。</param>
    /// <param name="context">命令上下文。</param>
    PageCommandOutcome Execute(PageCommandKind command, PageCommandContext context);

    /// <summary>异步执行一次页命令，默认退回同步执行。</summary>
    /// <param name="command">命中的命令标识。</param>
    /// <param name="context">命令上下文。</param>
    Task<PageCommandOutcome> ExecuteAsync(PageCommandKind command, PageCommandContext context) =>
        Task.FromResult(Execute(command, context));
}
