using Kuroe.Presentation.Contract;
using Kuroe.Application.Model;

namespace Kuroe.Presentation;

/// <summary>页面的交互控制：由视图事件驱动页面进入、刷新、返回、命令与退出。
/// 命中命令即把当前页面路径、命令标识、对象主体与该页正在展示的任务与执行快照交给执行端口，
/// 返回后重载当前页，层级路径与所在页保持不变。判定不依赖界面库，交互经端口注入，页面变化经事件交给界面重绘。</summary>
/// <param name="content">页面内容来源。</param>
/// <param name="interaction">交互端口，只承担退出确认等模态输入。</param>
/// <param name="commands">页命令的执行端口。</param>
public sealed class PageController(
    IPageContent content,
    IInteractionPort interaction,
    IPageCommandPort commands)
{
    private readonly PageNavigator _navigator = new(content, PageCatalog.Root());

    /// <summary>页面内容或页面栈发生变化，界面据此重绘。</summary>
    public event Action? Changed;

    /// <summary>导航器，供界面读取当前标题、正文与命令。</summary>
    public PageNavigator Navigator => _navigator;

    /// <summary>是否正在处理一次页面动作。</summary>
    public bool Busy { get; private set; }

    /// <summary>当前页是否受给定任务的变化影响：任务列表受任何任务变化影响，任务页只受所展示任务的变化影响。</summary>
    /// <param name="task">发生变化的任务号。</param>
    public bool AffectedBy(TaskId task) =>
        _navigator.WatchesTaskChanges && (_navigator.Task is null || _navigator.Task.Id == task);

    /// <summary>进入主菜单并读一次内容。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _navigator.StartAsync(cancellationToken).ConfigureAwait(true);
        Changed?.Invoke();
    }

    /// <summary>直接从主菜单进入某个入口，不在主菜单时先逐级返回主菜单。</summary>
    /// <param name="name">入口名，取层级路径第二段的页面名。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task OpenRootAsync(string name, CancellationToken cancellationToken = default)
    {
        if (Busy)
        {
            return;
        }

        Busy = true;

        try
        {
            await OpenRootCoreAsync(name, cancellationToken).ConfigureAwait(true);
            Changed?.Invoke();
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>进入主菜单入口的共用路径，调用方负责占用与释放忙碌标记。</summary>
    private async Task OpenRootCoreAsync(string name, CancellationToken cancellationToken)
    {
        while (!_navigator.Current.IsRoot)
        {
            await _navigator.BackAsync(cancellationToken).ConfigureAwait(true);
        }

        PageDescriptor? target = _navigator.Children.FirstOrDefault(child =>
            string.Equals(child.Name, name, StringComparison.Ordinal));
        if (target is not null)
        {
            await _navigator.EnterAsync(target, cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>刷新当前页面，主菜单不刷新，避免首屏横幅只出现一次的语义被重读抹掉。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        _navigator.Current.IsRoot
            ? Task.CompletedTask
            : ApplyAsync(new PageMenuItem(PageNames.Refresh, PageAction.Refresh), cancellationToken);

    /// <summary>重读当前页面，主菜单也重读以更新服务器状态与概览；不改变菜单是否提供刷新项。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task ResyncAsync(CancellationToken cancellationToken = default) =>
        ApplyAsync(new PageMenuItem(PageNames.Refresh, PageAction.Refresh), cancellationToken);

    /// <summary>返回上级页面，已在主菜单时保持不动。</summary>
    /// <param name="cancellationToken">取消标记。</param>
    public Task<bool> BackAsync(CancellationToken cancellationToken = default) =>
        ApplyAsync(new PageMenuItem(PageNames.Back, PageAction.Back), cancellationToken);

    /// <summary>按菜单项推进：退出项先再次确认，命令项交给执行端口后按去向重载、返回或进入，其余按导航动作走。</summary>
    /// <param name="item">菜单项。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public Task<bool> ApplyAsync(PageMenuItem item, CancellationToken cancellationToken = default) =>
        ApplyAsync(item, null, cancellationToken);

    /// <summary>按菜单项推进，命令项带上页面表单的可编辑字段取值。</summary>
    /// <param name="item">菜单项。</param>
    /// <param name="values">页面表单取值，当前页没有表单时为空。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<bool> ApplyAsync(
        PageMenuItem item,
        IReadOnlyList<string>? values,
        CancellationToken cancellationToken = default)
    {
        if (Busy)
        {
            return false;
        }

        Busy = true;

        try
        {
            bool exit;
            if (item.Action == PageAction.Exit)
            {
                exit = ConfirmedExit();
            }
            else if (item.Action == PageAction.Command)
            {
                if (item.Command is { } command)
                {
                    await ExecuteCommandAsync(command, item.Subject, null, values, cancellationToken).ConfigureAwait(true);
                }

                exit = false;
            }
            else
            {
                exit = await _navigator.ApplyAsync(item, cancellationToken).ConfigureAwait(true);
            }

            Changed?.Invoke();

            return exit;
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>激活块携带的动作：打开目标页或执行该动作的命令，走与菜单项相同的推进与重载路径。</summary>
    /// <param name="action">清单条目、表格行或树节点携带的动作。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task<bool> ActivateAsync(PageRowAction action, CancellationToken cancellationToken = default)
    {
        if (action.Action == PageAction.Command && action.Command is { } command)
        {
            if (Busy)
            {
                return false;
            }

            Busy = true;

            try
            {
                await ExecuteCommandAsync(command.Kind, command.Subject, null, null, cancellationToken).ConfigureAwait(true);
                if (action.AfterRoot is { Length: > 0 } root)
                {
                    await OpenRootCoreAsync(root, cancellationToken).ConfigureAwait(true);
                }

                Changed?.Invoke();

                return false;
            }
            finally
            {
                Busy = false;
            }
        }

        PageMenuItem? item = action.Action == PageAction.Open && action.Target is { } target
            ? new PageMenuItem(target.Name, PageAction.Open, target)
            : null;

        if (item is null)
        {
            return false;
        }

        return await ApplyAsync(item, cancellationToken).ConfigureAwait(true);
    }

    /// <summary>执行一条带可选输入的命令，层级路径与所在页按命令结果保持、返回或进入。</summary>
    /// <param name="command">要执行的命令。</param>
    /// <param name="text">命令附带的用户输入，没有内联输入时为空。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public Task RunCommandAsync(
        PageCommand command,
        string? text,
        CancellationToken cancellationToken) =>
        RunCommandAsync(command, text, null, cancellationToken);

    /// <summary>执行一条带可选输入与表单取值的命令。</summary>
    /// <param name="command">要执行的命令。</param>
    /// <param name="text">命令附带的用户输入，没有内联输入时为空。</param>
    /// <param name="values">页面表单的可编辑字段取值，当前页没有表单时为空。</param>
    /// <param name="cancellationToken">取消标记。</param>
    public async Task RunCommandAsync(
        PageCommand command,
        string? text = null,
        IReadOnlyList<string>? values = null,
        CancellationToken cancellationToken = default)
    {
        if (Busy)
        {
            return;
        }

        Busy = true;

        try
        {
            await ExecuteCommandAsync(command.Kind, command.Subject, text, values, cancellationToken).ConfigureAwait(true);
            Changed?.Invoke();
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>执行一条命令并按结果导航，调用方负责忙碌标记。</summary>
    private async Task ExecuteCommandAsync(
        PageCommandKind command,
        string? subject,
        string? text,
        IReadOnlyList<string>? values,
        CancellationToken cancellationToken)
    {
        PageCommandContext context = (_navigator.Context with
        {
            Subject = subject,
            Text = text,
            Values = values,
        }).At(_navigator.Path);
        PageCommandOutcome outcome = await commands.ExecuteAsync(command, context, cancellationToken).ConfigureAwait(true);
        switch (outcome.Disposition)
        {
            case PageCommandDisposition.Back:
                await _navigator.BackAsync(outcome.Levels, cancellationToken).ConfigureAwait(true);

                break;

            case PageCommandDisposition.Enter when outcome.Target is { } target:
                await _navigator.EnterAsync(target, cancellationToken).ConfigureAwait(true);

                break;

            default:
                await _navigator.ReloadAsync(cancellationToken).ConfigureAwait(true);

                break;
        }
    }

    /// <summary>退出前的再次确认，默认停在返回主菜单的选项，只有选中确认项才退出。</summary>
    public bool ConfirmedExit() =>
        interaction.Confirm(PageNames.ConfirmExit, PageNames.ConfirmExitYes, PageNames.ConfirmExitNo);
}
