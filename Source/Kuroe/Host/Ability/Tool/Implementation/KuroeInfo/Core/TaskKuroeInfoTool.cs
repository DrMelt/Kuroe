using ErrorOr;
using ExecutionSnapshot = Kuroe.Kernel.Execution.Shared.State.ExecutionSnapshot;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Usage;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>任务与执行的状态查询工具。只读，不产生状态改动。</summary>
public sealed class TaskKuroeInfoTool : ITool
{
    private readonly ITaskReader _registry;
    private readonly TimeProvider _time;

    /// <summary>详情里最近呈现的记录数。</summary>
    private const int JournalLimit = 10;

    /// <summary>输入取值一行能看到的文本长度。</summary>
    private const int ValueLimit = 70;

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>列出全部任务的函数定义。</summary>
    private static readonly ToolDefinition ListTasks = new(
        new ToolPath("KuroeInfo/ListTasks"),
        "列出全部用户任务：编号、标题、状态、节点进度与执行数。",
        [])
    {
        ReturnSchema = KuroeInfoToolSchemas.Tasks,
    };

    /// <summary>查看任务详情的函数定义。</summary>
    private static readonly ToolDefinition GetTask = new(
        new ToolPath("KuroeInfo/GetTask"),
        "查看指定用户任务的详情：目标、流程、执行节点状态与执行列表。",
        [ToolParameterFactory.Text(new ToolName("taskId"), "要查看的任务键，可用完整键或末尾 8 位", required: true)])
    {
        ReturnSchema = KuroeInfoToolSchemas.Task,
    };

    /// <summary>查看执行详情的函数定义。</summary>
    private static readonly ToolDefinition GetExecution = new(
        new ToolPath("KuroeInfo/GetExecution"),
        "查看指定用户任务的执行详情：请求用量、输入取值与执行过程。",
        [ToolParameterFactory.Text(new ToolName("executionId"), "要查看的执行号", required: true)])
    {
        ReturnSchema = KuroeInfoToolSchemas.Execution,
    };

    /// <summary>用任务与执行的索引建立载体。</summary>
    public TaskKuroeInfoTool(ITaskReader registry, TimeProvider time)
    {
        _registry = registry;
        _time = time;
        Functions =
        [
            ListTasks.BindData(_ => List()),
            GetTask.BindData(ShowTask),
            GetExecution.BindData(ShowExecution),
        ];
    }

    /// <summary>任务列表。</summary>
    private ErrorOr<ToolPayload> List()
    {
        IReadOnlyList<TaskSnapshot> tasks = _registry.Snapshots();

        TasksData data = new(
            [
                .. tasks.Select(task => new TaskListItemData(
                    task.Id.Short,
                    task.Title,
                    task.State.ToString(),
                    task.ProgressSteps,
                    task.TotalSteps,
                    task.LiveExecutions,
                    task.Executions.Count,
                    InfoLabels.Clock(task.LastActivityAt))),
            ]);

        return ToolDataJson.Payload(data, KuroeInfoToolJson.Default.TasksData);
    }

    /// <summary>按任务号查看详情，任务号非法或不存在时返回拒绝错误。</summary>
    private ErrorOr<ToolPayload> ShowTask(ToolArguments arguments)
    {
        string? text = arguments.Text(new ToolName("taskId"));
        if (string.IsNullOrWhiteSpace(text))
        {
            return ToolErrors.Argument("任务号不能为空。");
        }

        ErrorOr<TaskSnapshot> found = _registry.FindByReference(text.Trim());
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(TaskDetail(found.Value), KuroeInfoToolJson.Default.TaskDetailData);
    }

    /// <summary>按执行号查看详情，执行号非法或不存在时返回拒绝错误。</summary>
    private ErrorOr<ToolPayload> ShowExecution(ToolArguments arguments)
    {
        string? text = arguments.Text(new ToolName("executionId"));
        if (text is null || !int.TryParse(text, out int id) || id <= 0)
        {
            return ToolErrors.Argument($"执行号要写成数字，收到 {text ?? "空"}。");
        }

        ErrorOr<(TaskSnapshot Task, ExecutionSnapshot Execution)> found =
            _registry.FindOwnedExecution(new ExecutionId(id));
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(
            ExecutionDetail(found.Value.Task, found.Value.Execution),
            KuroeInfoToolJson.Default.ExecutionDetailData);
    }


    /// <summary>任务详情的结构化数据。</summary>
    private TaskDetailData TaskDetail(TaskSnapshot task) =>
        new(
            task.Id.Short,
            task.Title,
            task.State.ToString(),
            new TaskFlowData(task.View.Name, task.View.Kind, task.TotalSteps),
            [
                .. task.Inputs.Values.Select(input => new TaskInputData(
                    input.Port.ToString(),
                    input.Text)),
            ],
            [
                .. task.Pending.Select(pending => new TaskPendingData(
                    pending.Path,
                    pending.Kind.ToString(),
                    pending.Question)),
            ],
            [.. task.Executions.Select(execution => ExecutionSummary(task, execution))]);

    /// <summary>执行详情的结构化数据。</summary>
    private ExecutionDetailData ExecutionDetail(TaskSnapshot task, ExecutionSnapshot execution) =>
        new(
            execution.Id.Value,
            task.Id.Short,
            execution.Request.Step.ToString(),
            execution.State.ToString(),
            execution.Progress,
            execution.StartedAt is { } started ? InfoLabels.Clock(started) : null,
            execution.FinishedAt is { } finished ? InfoLabels.Clock(finished) : null,
            ElapsedSeconds(execution),
            Usage(execution.Usage),
            [
                .. execution.Request.Inputs.Select(value => new ExecutionInputData(
                    value.Port.ToString(),
                    value.Source,
                    OneLine(value.Text))),
            ],
            Process(execution.Journal, 0),
            execution.Failures.Count > 0 ? execution.Failures[0] : null);

    /// <summary>列表中的执行概况。</summary>
    private TaskExecutionData ExecutionSummary(TaskSnapshot task, ExecutionSnapshot execution) =>
        new(
            execution.Id.Value,
            task.RoundOf(execution),
            execution.State.ToString(),
            execution.Progress,
            Usage(execution.Usage),
            ElapsedSeconds(execution));

    /// <summary>执行耗时秒数。</summary>
    private double ElapsedSeconds(ExecutionSnapshot execution)
    {
        TimeSpan elapsed = (execution.FinishedAt ?? _time.GetUtcNow()) - (execution.StartedAt ?? execution.CreatedAt);

        return Math.Round(elapsed.TotalSeconds, 2, MidpointRounding.ToZero);
    }

    /// <summary>用量数据。</summary>
    private static ExecutionUsageData Usage(ExecutionUsage usage) =>
        new(
            usage.RequestCount,
            usage.RequestsWithoutUsage,
            usage.Tokens.Input,
            usage.Tokens.Output,
            usage.Tokens.Total,
            usage.Tokens.CachedInput,
            usage.Tokens.Reasoning,
            usage.ContextTokens);

    /// <summary>过程记录数据，只取最近条目。</summary>
    private static ExecutionProcessData Process(IReadOnlyList<JournalEntry> entries, int dropped) =>
        new(
            dropped,
            [
                .. entries.TakeLast(JournalLimit).Select(entry => new ExecutionJournalData(
                    InfoLabels.Clock(entry.At),
                    entry.Level.ToString(),
                    entry.Label,
                    entry.Text)),
            ]);

    /// <summary>上下文内容压成一行并截断。</summary>
    private static string OneLine(string text)
    {
        string flat = text.Replace('\n', ' ').Replace('\r', ' ');

        return flat.Length <= ValueLimit ? flat : string.Concat(flat.AsSpan(0, ValueLimit), "…");
    }
}
