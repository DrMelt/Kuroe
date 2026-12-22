using ErrorOr;
using ExecutionSnapshot = Kuroe.Kernel.Execution.Contract.State.ExecutionSnapshot;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>任务与执行快照到查询数据的映射。只读取快照、执行报告解码目录与当前时间，不产生状态改动。</summary>
internal sealed class TaskInfoView(
    TimeProvider time,
    ExecutionReportDecoderCatalog decoders)
{
    /// <summary>任务详情的结构化数据，执行列表与开始输入按上限截断。</summary>
    public TaskDetailData TaskDetail(TaskSnapshot task)
    {
        IReadOnlyList<TaskExecutionData> executions =
        [
            .. task.Executions
                .TakeLast(KuroeInfoOutputLimit.Executions)
                .Select(execution => ExecutionSummary(task, execution)),
        ];

        return new(
            task.Id.DisplayKey,
            task.Title,
            task.State,
            new TaskFlowData(task.View.Name, task.View.Kind, task.TotalSteps),
            [
                .. task.Inputs.Values.Select(input => new TaskInputData(
                    input.Port.ToString(),
                    Limit(input.Text, KuroeInfoOutputLimit.InputCharacters),
                    input.Text.Length > KuroeInfoOutputLimit.InputCharacters)),
            ],
            [
                .. task.Pending.Select(pending => new TaskPendingData(
                    pending.Path,
                    pending.Kind,
                    LimitOrNull(pending.Question, KuroeInfoOutputLimit.QuestionCharacters),
                    pending.Question is { Length: > KuroeInfoOutputLimit.QuestionCharacters })),
            ],
            executions,
            task.Executions.Count,
            task.Executions.Count > KuroeInfoOutputLimit.Executions);
    }

    /// <summary>执行详情的结构化数据，输入、过程记录与失败说明按上限截断。</summary>
    public ExecutionDetailData ExecutionDetail(TaskSnapshot task, ExecutionSnapshot execution)
    {
        string? failure = execution.Failures.Count > 0 ? execution.Failures[0].Message : null;
        bool failureTruncated = failure is { Length: > KuroeInfoOutputLimit.FailureCharacters };
        string? failureText = failure is { } failureValue && failureTruncated
            ? Limit(failureValue, KuroeInfoOutputLimit.FailureCharacters)
            : failure;

        return new(
            execution.Id.Value,
            task.Id.DisplayKey,
            execution.Request.Step.ToString(),
            execution.State,
            execution.Progress,
            execution.StartedAt is { } started ? InfoText.Clock(started) : null,
            execution.FinishedAt is { } finished ? InfoText.Clock(finished) : null,
            ElapsedSeconds(execution),
            Summary(execution),
            [
                .. execution.Request.Inputs.Select(Input),
            ],
            Process(task, execution),
            failureText,
            failureTruncated);
    }

    /// <summary>列表中的执行概况。</summary>
    private TaskExecutionData ExecutionSummary(TaskSnapshot task, ExecutionSnapshot execution) =>
        new(
            execution.Id.Value,
            task.RoundOf(execution),
            execution.State,
            execution.Progress,
            ElapsedSeconds(execution));

    /// <summary>执行耗时秒数。</summary>
    private double ElapsedSeconds(ExecutionSnapshot execution)
    {
        TimeSpan elapsed = (execution.FinishedAt ?? time.GetUtcNow()) - (execution.StartedAt ?? execution.CreatedAt);

        return Math.Round(elapsed.TotalSeconds, 2, MidpointRounding.ToZero);
    }

    /// <summary>执行器给出的摘要字段，只在查询详情时作为补充信息返回。</summary>
    private List<ExecutionSummaryFieldData> Summary(ExecutionSnapshot execution)
    {
        ErrorOr<ExecutionReportData?> summary = decoders.Summary(execution);
        if (summary.IsError || summary.Value is not { } report)
        {
            return [];
        }

        List<ExecutionSummaryFieldData> fields = [];
        foreach (ExecutionReportField field in report.Fields)
        {
            switch (field.Key)
            {
                case "requests" when field.Value is ExecutionReportValue.Requests requests:
                    fields.Add(new ExecutionSummaryFieldData(
                        "请求次数",
                        Limit(InfoText.Requests(requests), KuroeInfoOutputLimit.SummaryValueCharacters)));
                    break;
                case "context" when field.Value is ExecutionReportValue.Context context:
                    fields.Add(new ExecutionSummaryFieldData(
                        "上下文",
                        Limit(InfoText.Context(context), KuroeInfoOutputLimit.SummaryValueCharacters)));
                    break;
                case "tokens" when field.Value is ExecutionReportValue.Tokens tokens:
                    foreach ((string label, string value) in InfoText.TokenEntries(tokens))
                    {
                        fields.Add(new ExecutionSummaryFieldData(
                            label,
                            Limit(value, KuroeInfoOutputLimit.SummaryValueCharacters)));
                    }

                    break;
                default:
                    fields.Add(new ExecutionSummaryFieldData(
                        field.Key,
                        Limit(InfoText.Value(field.Value), KuroeInfoOutputLimit.SummaryValueCharacters)));
                    break;
            }
        }

        return fields;
    }

    /// <summary>过程记录数据，只取最近条目，单条文本按上限截断。</summary>
    private static ExecutionProcessData Process(TaskSnapshot task, ExecutionSnapshot execution)
    {
        IReadOnlyList<ProcessRecordEntry> entries =
        [
            .. task.RecordEntries.Where(entry => entry.Execution == execution.Id),
        ];
        IReadOnlyList<ProcessRecordEntry> kept = [.. entries.TakeLast(KuroeInfoOutputLimit.ProcessRecordEntries)];

        return new(
            entries.Count - kept.Count,
            [
                .. kept.Select(entry => new ExecutionProcessRecordData(
                    InfoText.Clock(entry.At),
                    entry.Level,
                    entry.Format,
                    entry.Label,
                    Limit(entry.Text, KuroeInfoOutputLimit.ProcessRecordCharacters),
                    entry.Text.Length > KuroeInfoOutputLimit.ProcessRecordCharacters,
                    Limit(entry.Payload, KuroeInfoOutputLimit.ProcessRecordPayloadCharacters),
                    entry.Payload.Length > KuroeInfoOutputLimit.ProcessRecordPayloadCharacters)),
            ]);
    }

    /// <summary>一个执行输入：上下文内容压成一行并按上限截断。</summary>
    private static ExecutionInputData Input(ExecutionInputValue value)
    {
        string flat = value.Text.Replace('\n', ' ').Replace('\r', ' ');
        bool truncated = flat.Length > KuroeInfoOutputLimit.OneLineCharacters;

        return new ExecutionInputData(
            value.Port.ToString(),
            value.Source,
            truncated ? Cut(flat, KuroeInfoOutputLimit.OneLineCharacters) : flat,
            truncated);
    }

    /// <summary>按字符上限截断文本，保留原文前缀。</summary>
    private static string Limit(string text, int limit) =>
        text.Length <= limit ? text : Cut(text, limit);

    /// <summary>取原文前缀，不切开代理对。</summary>
    private static string Cut(string text, int limit)
    {
        int length = limit;
        if (length > 0 && char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }

        return text[..length];
    }

    /// <summary>按字符上限截断可空文本，空值保持为空。</summary>
    private static string? LimitOrNull(string? text, int limit) =>
        text is null ? null : Limit(text, limit);
}
