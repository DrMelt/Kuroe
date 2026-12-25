namespace Kuroe.Presentation.Contract;

/// <summary>页命令的执行端口：页面循环把命中的命令标识与命令上下文交给它，执行完返回去向。</summary>
public interface IPageCommandPort
{
    /// <summary>异步执行一次页命令。</summary>
    /// <param name="command">命中的命令标识。</param>
    /// <param name="context">命令上下文。</param>
    /// <param name="cancellationToken">取消标记。</param>
    Task<PageCommandOutcome> ExecuteAsync(
        PageCommandKind command,
        PageCommandContext context,
        CancellationToken cancellationToken = default);
}
