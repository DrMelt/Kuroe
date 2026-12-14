using Kuroe.Console.Navigation;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Console.PortContract;

/// <summary>页面命令的上下文：命令所在页面的层级路径、该页正展示的任务与执行快照，以及本次命令的对象主体、
/// 内联输入与表单取值。任务与执行快照只进入这里，由页面控制器交给命令端口，页面内容不承载它们。
/// 所有取值给默认值，调用方只填本次命令需要的部分。</summary>
internal sealed record PageCommandContext
{
    /// <summary>命令所在页面的层级路径，没有定位需求时为空。</summary>
    public PagePath? Page { get; init; }

    /// <summary>该页正展示的任务快照，没有时为空。</summary>
    public TaskSnapshot? Task { get; init; }

    /// <summary>该页正展示的执行快照，没有时为空。</summary>
    public ExecutionSnapshot? Execution { get; init; }

    /// <summary>命令作用的规范对象标识，没有对象主体时为空。</summary>
    public string? Subject { get; init; }

    /// <summary>命令附带的用户输入，没有内联输入时为空。</summary>
    public string? Text { get; init; }

    /// <summary>页面表单的可编辑字段取值，按字段声明顺序，当前页没有表单时为空。</summary>
    public IReadOnlyList<string>? Values { get; init; }

    /// <summary>补上命令所在页面的层级路径。</summary>
    /// <param name="page">页面在层级中的位置。</param>
    public PageCommandContext At(PagePath page) => this with { Page = page };

    /// <summary>换一个对象主体。</summary>
    /// <param name="subject">命令作用的规范对象标识。</param>
    public PageCommandContext With(string? subject) => this with { Subject = subject };
}