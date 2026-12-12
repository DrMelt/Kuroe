using ErrorOr;
using Kuroe.Console.Ports;
using Kuroe.Kernel.Execution.Shared.Records;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>执行详情的内容构建：基础段只给通用执行信息，依次是概要字段、输入取值、失败说明与过程记录；
/// 概要含任务、节点、轮次、状态与用量、起止与耗时。执行器自己的数据一律取自执行表现目录按执行器身份
/// 给出的表现段，排在概要之后，不按节点种类判断，也没有未知执行器的回退表现。</summary>
/// <param name="presentations">执行表现目录。</param>
/// <param name="recordPresentations">过程记录展示目录。</param>
internal sealed class ExecutionDetail(
    ExecutionPresentationCatalog presentations,
    ProcessRecordPresentationCatalog recordPresentations)
{
    /// <summary>执行详情的基础段与执行器表现段，按段序。表现段解码失败时在执行器位置给出错误段，
    /// 通用概要、输入、输出、失败与过程记录照常给出。</summary>
    /// <param name="task">执行所属的任务快照。</param>
    /// <param name="execution">执行快照。</param>
    /// <param name="now">取当前时刻以算未收口执行的耗时。</param>
    public IReadOnlyList<PageSegment> Segments(
        TaskSnapshot task,
        ExecutionSnapshot execution,
        DateTimeOffset now)
    {
        ErrorOr<FlowPresentationSection> section = presentations.Section(execution);
        List<PageSegment> segments = [new PageSegment.Fields(Fields(task, execution, now)) { Title = "概要" }];
        if (section.IsError)
        {
            segments.Add(new PageSegment.Text(
                [.. section.ErrorsOrEmptyList.Select(error => PageLine.Error(error.Description))])
            {
                Title = "执行器表现",
            });
        }
        else
        {
            segments.AddRange(PageSegments.Of([section.Value]));
        }

        AddInputs(segments, execution);
        AddOutputs(segments, execution);
        AddFailures(segments, execution);
        segments.AddRange(Records(task, execution));

        return segments;
    }

    /// <summary>概要字段：任务、节点、轮次、状态、用量、开始、结束与耗时。用量按请求次数、token 与上下文给出。</summary>
    private static List<PageField> Fields(
        TaskSnapshot task,
        ExecutionSnapshot execution,
        DateTimeOffset now)
    {
        List<PageField> fields =
        [
            new("任务", Truncation.Marked($"{task.Id} {task.Title}", Truncation.ValueLimit), Tone.Normal),
            new("节点", execution.Request.Step.Value, Tone.Normal),
            new("轮次", $"第 {task.RoundOf(execution)} 轮", Tone.Normal),
            new("状态", Labels.Activity(execution.State, execution.Progress), Tone.Normal),
            new("请求次数", Labels.Requests(execution.Usage), Tone.Normal),
        ];

        fields.AddRange(Labels.TokenEntries(execution.Usage)
            .Select(entry => new PageField(entry.Label, entry.Value, Tone.Normal)));

        fields.Add(new PageField("上下文", Labels.Context(execution.Usage), Tone.Normal));
        fields.Add(new PageField("开始", Labels.Clock(execution.StartedAt), Tone.Normal));
        fields.Add(new PageField("结束", Labels.Clock(execution.FinishedAt), Tone.Normal));
        fields.Add(new PageField(
            "耗时",
            Labels.Elapsed((execution.FinishedAt ?? now) - (execution.StartedAt ?? execution.CreatedAt)),
            Tone.Normal));

        return fields;
    }

    /// <summary>输入取值表格段：来源、目标输入端口与内容分列，内容一行内截断并标注；没有输入时给提示段。</summary>
    private static void AddInputs(List<PageSegment> segments, ExecutionSnapshot execution)
    {
        if (execution.Request.Inputs.Count == 0)
        {
            segments.Add(new PageSegment.Entries([PageEntry.Plain("没有取到任何来源内容。", Tone.Hint)])
            {
                Title = "输入取值 0 条",
            });

            return;
        }

        List<PageTableRow> rows =
        [
            .. execution.Request.Inputs.Select(value => new PageTableRow(
            [
                value.Source is { Length: > 0 } source ? source : "—",
                value.Port.Value,
                Truncation.Marked(value.Text, Truncation.ValueLimit),
            ])),
        ];

        segments.Add(new PageSegment.Table(new PageTable(["来源", "端口", "内容"], rows))
        {
            Title = $"输入取值 {rows.Count} 条",
            ScrollsWithRegion = true,
        });
    }

    /// <summary>输出取值表格段：端口、类型、内容与触发位分列，内容一行内截断并标注；没有输出时给提示段。</summary>
    private static void AddOutputs(List<PageSegment> segments, ExecutionSnapshot execution)
    {
        IReadOnlyList<FlowPortView> outputs = FlowExecutionOutputs.Of(execution.Output);
        if (outputs.Count == 0)
        {
            segments.Add(new PageSegment.Entries([PageEntry.Plain("没有产出。", Tone.Hint)])
            {
                Title = "输出 0 个",
            });

            return;
        }

        List<PageTableRow> rows =
        [
            .. outputs.Select(output => new PageTableRow(
            [
                output.Name,
                output.Kind,
                output.Text is { Length: > 0 } text
                    ? Truncation.Marked(text, Truncation.ValueLimit)
                    : "—",
                output.Fires ? "是" : "否",
            ])),
        ];

        segments.Add(new PageSegment.Table(new PageTable(["端口", "类型", "内容", "触发"], rows))
        {
            Title = $"输出 {rows.Count} 个",
            ScrollsWithRegion = true,
        });
    }

    /// <summary>失败说明文本段：逐条保留原始换行，每条按错误色呈现。</summary>
    private static void AddFailures(List<PageSegment> segments, ExecutionSnapshot execution)
    {
        if (execution.Failures.Count == 0)
        {
            return;
        }

        List<PageLine> lines = [];
        foreach (string failure in execution.Failures)
        {
            if (string.IsNullOrWhiteSpace(failure))
            {
                lines.Add(PageLine.Error("  —"));

                continue;
            }

            string[] parts = RecordText.Lines(failure);
            lines.Add(PageLine.Error($"  {parts[0]}"));
            lines.AddRange(parts.Skip(1).Select(line => PageLine.Error($"    {line}")));
        }

        segments.Add(new PageSegment.Text(lines) { Title = $"失败 {execution.Failures.Count} 条" });
    }

    /// <summary>过程记录：按格式取展示段，没有记录时给出空提示。</summary>
    private IReadOnlyList<PageSegment> Records(TaskSnapshot task, ExecutionSnapshot execution)
    {
        IReadOnlyList<ProcessRecordEntry> entries =
        [
            .. task.RecordEntries.Where(entry => entry.Execution == execution.Id),
        ];

        if (entries.Count == 0)
        {
            return RecordSegments.Of(
                entries,
                recordPresentations,
                title: "过程记录",
                emptyHint: execution.State.IsLive() ? "还没有记录。" : "没有过程记录。");
        }

        return RecordSegments.Of(entries, recordPresentations, title: "过程记录", emptyHint: "没有过程记录。");
    }
}