using ErrorOr;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui;

/// <summary>页面内容的只读来源：主菜单给首屏横幅，任务页按层级给出任务列表、任务概览、
/// 执行详情（含逐级上游执行）与节点树、过程记录两个只读页，其余页面在后续拆分项接入。
/// 行、命令、动态下级页与页名在此给出，渲染由界面决定。
/// 命令只取自该页正展示的任务或执行快照，展示层不自行枚举等待登记。</summary>
/// <param name="tasks">任务快照的只读查询面。</param>
/// <param name="summary">启动摘要，供首屏横幅使用。</param>
/// <param name="time">打时间戳用的时钟，用于算未收口执行的耗时。</param>
internal sealed class TuiPageContent(
    ITaskReader tasks,
    StartupSummary summary,
    TimeProvider time) : IPageContent
{
    private readonly StartupBanner _banner = new(summary);

    /// <inheritdoc/>
    public PageView Read(PagePath path)
    {
        IReadOnlyList<string> keys = path.Keys;
        if (keys.Count == 0)
        {
            return Missing();
        }

        if (keys.Count == 1)
        {
            return PageView.Text(_banner.Next());
        }

        return keys[1] == PageNames.Tasks ? TaskPage(keys) : Missing();
    }

    /// <summary>任务层级：任务列表、任务概览、执行详情与两个只读页，页面标识逐级定位。
    /// 执行详情可以再给出上游执行，深度不限，任务键取第三级、执行号取末级，正文与四级时一致。</summary>
    private PageView TaskPage(IReadOnlyList<string> keys)
    {
        if (keys.Count == 2)
        {
            return TaskList();
        }

        return keys.Count switch
        {
            3 => UnderTask(keys[2]),
            4 => Nested(keys[2], keys[3]),
            _ => UpstreamExecution(keys[2], keys[^1]),
        };
    }

    /// <summary>上游执行的执行详情：概览之下的任意深度都按末级执行标识定位，任务键仍取第三级，
    /// 正文、命令、页名与快照与四级时一致；末级不是执行标识时给未接入提示。</summary>
    private PageView UpstreamExecution(string taskKey, string key) =>
        PageKeys.TryExecution(key, out _) ? Execution(taskKey, key) : Missing();

    /// <summary>任务列表：一行一个任务，下级页为各任务概览，命令为提交与清理。</summary>
    private PageView TaskList()
    {
        IReadOnlyList<TaskSnapshot> snapshots = tasks.Snapshots();

        return new PageView(TaskListLines.Of(snapshots))
        {
            Commands = [PageCommand.SubmitTask, PageCommand.ClearSettled],
            Children =
            [
                .. snapshots.Select(snapshot => new PageDescriptor(
                    PageKeys.Task(snapshot.Id),
                    Labels.TaskPage(snapshot.Id, snapshot.Title),
                    [])),
            ],
        };
    }

    /// <summary>任务下的页面：任务概览、节点树或过程记录。</summary>
    private PageView UnderTask(string key)
    {
        if (PageKeys.TaskKeyOf(key, PageKeys.TreeNodePrefix) is { } treeKey)
        {
            return WithTask(treeKey, TreeNodePage);
        }

        return PageKeys.TaskKeyOf(key, PageKeys.JournalPrefix) is { } journalKey
            ? WithTask(journalKey, JournalPage)
            : Overview(key);
    }

    /// <summary>任务概览：字段、待处理、阻塞与执行清单，下级页为各执行详情与两个只读页。</summary>
    private PageView Overview(string taskKey)
    {
        if (!TaskId.TryParse(taskKey, out TaskId id))
        {
            return Missing();
        }

        ErrorOr<TaskSnapshot> found = tasks.Find(id);
        if (found.IsError)
        {
            return Failure(found.ErrorsOrEmptyList);
        }

        TaskSnapshot task = found.Value;

        return PageView.OfTask(TaskOverviewLines.Of(task), task) with
        {
            Children = TaskChildren(task),
            Name = Labels.TaskPage(task.Id, task.Title),
        };
    }

    /// <summary>任务再下一层的页面：执行详情、节点树或过程记录；再深的上游执行同样按末级执行标识定位。</summary>
    private PageView Nested(string taskKey, string key)
    {
        if (PageKeys.TaskKeyOf(key, PageKeys.TreeNodePrefix) is { } treeKey)
        {
            return WithTask(treeKey, TreeNodePage);
        }

        return PageKeys.TaskKeyOf(key, PageKeys.JournalPrefix) is { } journalKey
            ? WithTask(journalKey, JournalPage)
            : Execution(taskKey, key);
    }

    /// <summary>执行详情：概要、输入取值、契约端口与过程记录，下级页为上游执行，命令为停止该执行。</summary>
    private PageView Execution(string taskKey, string key)
    {
        if (!PageKeys.TryExecution(key, out ExecutionId execution) || !TaskId.TryParse(taskKey, out _))
        {
            return Missing();
        }

        ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> found = tasks.FindOwnedExecution(execution);
        if (found.IsError)
        {
            return Failure(found.ErrorsOrEmptyList);
        }

        (TaskSnapshot owner, ExecutionSnapshot snapshot) = found.Value;

        return PageView.OfExecution(
            ExecutionDetailLines.Of(owner, snapshot, time.GetUtcNow()),
            owner,
            snapshot) with
        {
            Children = Upstreams(snapshot),
            Name = Labels.ExecutionPage(snapshot.Id, snapshot.Request.Step.Value),
        };
    }

    /// <summary>任务概览的下级页：各执行详情，以及节点树与过程记录两个只读页。</summary>
    private static IReadOnlyList<PageDescriptor> TaskChildren(TaskSnapshot task) =>
    [
        .. task.Executions
            .OrderBy(execution => execution.Id.Value)
            .Select(execution => new PageDescriptor(
                PageKeys.Execution(execution.Id),
                Labels.ExecutionPage(execution.Id, execution.Request.Step.Value),
                [])),
        new PageDescriptor(PageKeys.TreeNode(task.Id), PageNames.NodeTree, []) { ReadOnly = true },
        new PageDescriptor(PageKeys.Journal(task.Id), PageNames.Journal, []) { ReadOnly = true },
    ];

    /// <summary>执行详情的下级页：上游执行。</summary>
    private IReadOnlyList<PageDescriptor> Upstreams(ExecutionSnapshot execution)
    {
        if (execution.ContinuedFrom is not { } upstream)
        {
            return [];
        }

        string name = tasks.FindExecution(upstream) is { IsError: false } found
            ? Labels.ExecutionPage(upstream, found.Value.Request.Step.Value)
            : upstream.ToString();

        return [new PageDescriptor(PageKeys.Execution(upstream), name, [])];
    }

    /// <summary>节点树只读页。</summary>
    private PageView TreeNodePage(TaskSnapshot task) =>
        PageView.Text(TreeNodeLines.Of(task, time.GetUtcNow())) with { Name = PageNames.NodeTree };

    /// <summary>过程记录只读页。</summary>
    private static PageView JournalPage(TaskSnapshot task) =>
        PageView.Text(JournalLines.Of(task.Journal, task.DroppedJournal)) with { Name = PageNames.Journal };

    /// <summary>取任务后交给页面构建，任务不存在时给出错误行。</summary>
    private PageView WithTask(string taskKey, Func<TaskSnapshot, PageView> page)
    {
        if (!TaskId.TryParse(taskKey, out TaskId id))
        {
            return Missing();
        }

        ErrorOr<TaskSnapshot> found = tasks.Find(id);

        return found.IsError ? Failure(found.ErrorsOrEmptyList) : page(found.Value);
    }

    /// <summary>页面尚未接入或标识无法定位时的提示。</summary>
    private static PageView Missing() => PageView.Text([new ContentLine(PageNames.Missing, Tone.Hint)]);

    /// <summary>取不到快照时逐条写出错误说明。</summary>
    private static PageView Failure(IReadOnlyList<Error> errors) =>
        PageView.Text([.. errors.Select(error => new ContentLine(error.Description, Tone.Error))]);
}