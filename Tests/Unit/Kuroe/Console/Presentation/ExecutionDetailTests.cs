using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Shared.Output;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>执行详情的内容构建：基础段只给通用执行信息（任务、节点、轮次、状态、用量、起止与耗时），
/// 执行器自己的数据一律取自执行表现目录按执行器身份给出的表现段，不按节点种类判断；输入取值、失败说明与过程记录
/// 各成一段，取不到表现段时给出错误而不是退化表现。</summary>
public sealed class ExecutionDetailTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 10, 0, TimeSpan.Zero);

    [Fact(DisplayName = "概要给出任务、节点、轮次、状态与起止耗时")]
    public void Summary_states_the_general_execution_facts()
    {
        IReadOnlyList<PageField> fields = PageViews.Fields(
            Detail().Segments(Task(Step("节点甲")), TaskSnapshots.Snapshot(7), Now));

        Assert.Contains(fields, field => field.Text == "节点：节点甲");
        Assert.StartsWith("任务：", Assert.Single(fields, field => field.Label == "任务").Text, StringComparison.Ordinal);
        Assert.Contains(fields, field => field.Text == "轮次：第 1 轮");
        Assert.Contains(fields, field => field.Text.StartsWith("状态：", StringComparison.Ordinal));
        Assert.Contains(fields, field => field.Label == "开始");
        Assert.Contains(fields, field => field.Label == "结束");
        Assert.Contains(fields, field => field.Label == "耗时");
        Assert.DoesNotContain(fields, field => field.Label == "模型");
        Assert.DoesNotContain(fields, field => field.Label == "继续来源");
    }

    [Fact(DisplayName = "执行器数据来自表现目录按执行器身份给出的表现段")]
    public void Executor_data_comes_from_the_presentation_catalog()
    {
        IReadOnlyList<PageSegment> segments =
            Detail().Segments(Task(Step("节点甲")), TaskSnapshots.Snapshot(7), Now);

        PageSegment.Fields executor = Assert.Single(
            segments.OfType<PageSegment.Fields>(),
            segment => segment.Title == TestPresentations.SectionOfPage.Title);
        Assert.Contains(executor.Values, field => field.Text == "阶段：成功");
        Assert.Contains(
            PageViews.Texts(segments),
            line => line.Text == "样例执行信息。" && line.Tone == Tone.Normal);

        // 非模型节点的执行同样取表现段，不按节点种类分支
        Assert.Contains(
            PageViews.Texts(Detail().Segments(Task(Step("节点甲") with { Kind = "Command" }),
                TaskSnapshots.Snapshot(7), Now)),
            line => line.Text == "样例执行信息。");
    }

    [Fact(DisplayName = "没有提供者时在执行器位置给出错误段且保留通用段")]
    public void A_missing_provider_reports_an_error_segment()
    {
        ExecutionDetail detail = new(new ExecutionPresentationCatalog(), new ProcessRecordPresentationCatalog());

        IReadOnlyList<PageSegment> segments =
            detail.Segments(Task(Step("节点甲")), TaskSnapshots.Snapshot(7), Now);

        Assert.Equal("概要", segments[0].Title);
        PageSegment.Text error = Assert.Single(
            segments.OfType<PageSegment.Text>(),
            segment => segment.Title == "执行器表现");
        Assert.Contains(error.Lines, line => line.Tone == Tone.Error);
        Assert.Contains(segments, segment => segment.Title == "输入取值 0 条");
        Assert.Contains(segments, segment => segment.Title == "输出 0 个");
    }

    [Fact(DisplayName = "执行详情按段序给出概要、执行器表现、输入、输出、失败与过程记录")]
    public void The_segments_follow_the_documented_order()
    {
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(7, ExecutionState.Failed) with
        {
            Failures = ["失败一"],
        };

        IReadOnlyList<PageSegment> segments = Detail().Segments(Task(Step("节点甲")), execution, Now);

        Assert.Equal(
            [
                typeof(PageSegment.Fields),
                typeof(PageSegment.Fields),
                typeof(PageSegment.Text),
                typeof(PageSegment.Entries),
                typeof(PageSegment.Entries),
                typeof(PageSegment.Text),
                typeof(PageSegment.Text),
            ],
            segments.Select(segment => segment.GetType()));
        Assert.Equal("概要", segments[0].Title);
        Assert.Equal(TestPresentations.SectionOfPage.Title, segments[1].Title);
        Assert.Equal("样例执行信息。", Assert.Single(((PageSegment.Text)segments[2]).Lines).Text);
        Assert.Equal("输入取值 0 条", segments[3].Title);
        Assert.Equal("输出 0 个", segments[4].Title);
        Assert.Equal("失败 1 条", segments[5].Title);
        Assert.Equal("过程记录", segments[6].Title);
    }

    [Fact(DisplayName = "输入取值进入表格，内容超长时截断并标注")]
    public void Inputs_form_a_table_with_truncated_content()
    {
        string longText = new('值', Truncation.ValueLimit + 5);
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Running,
            [
                new ExecutionInputValue(new ExecutionPortName("目标"), longText, "静态"),
                new ExecutionInputValue(new ExecutionPortName("仓库"), "路径", "绑定"),
            ]);

        IReadOnlyList<PageSegment> segments = Detail().Segments(Task(Step("节点甲")), execution, Now);
        PageSegment.Table inputs = Assert.Single(
            segments.OfType<PageSegment.Table>(),
            segment => segment.Title?.StartsWith("输入取值", StringComparison.Ordinal) == true);

        Assert.Equal(["来源", "端口", "内容"], inputs.Value.Columns);
        Assert.Contains(
            inputs.Value.Rows,
            row => row.Cells[0] == "静态"
                && row.Cells[1] == "目标"
                && row.Cells[2] == $"{new string('值', Truncation.ValueLimit)}{Truncation.Mark}");
        Assert.Contains(inputs.Value.Rows, row => row.Cells[0] == "绑定" && row.Cells[2] == "路径");
        Assert.True(inputs.ScrollsWithRegion);
    }

    [Fact(DisplayName = "输出取值进入表格，端口、类型、内容与触发位分列")]
    public void Outputs_form_a_table_with_port_kind_content_and_trigger()
    {
        ExecutionPortName port = new("结论");
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Succeeded,
            outputs: [new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)]) with
        {
            Outputs = new ExecutionOutputState(
                ExecutionOutputCache.Empty.WriteTo(
                    ExecutionOutputOrigin.Executor,
                    [new ExecutionOutputValue(port, "完成") { Fires = true }])),
        };

        IReadOnlyList<PageSegment> segments = Detail().Segments(Task(Step("节点甲")), execution, Now);
        PageSegment.Table outputs = Assert.Single(
            segments.OfType<PageSegment.Table>(),
            segment => segment.Title?.StartsWith("输出", StringComparison.Ordinal) == true);

        Assert.Equal(["端口", "类型", "内容", "触发"], outputs.Value.Columns);
        PageTableRow row = Assert.Single(outputs.Value.Rows);
        Assert.Equal("结论", row.Cells[0]);
        Assert.Equal("Text", row.Cells[1]);
        Assert.Equal("完成", row.Cells[2]);
        Assert.Equal("是", row.Cells[3]);
        Assert.True(outputs.ScrollsWithRegion);
    }

    [Fact(DisplayName = "没有产出时给提示段")]
    public void No_output_produces_a_hint_segment()
    {
        IReadOnlyList<PageSegment> segments =
            Detail().Segments(Task(Step("节点甲")), TaskSnapshots.Snapshot(7), Now);

        PageSegment.Entries outputs = Assert.Single(
            segments.OfType<PageSegment.Entries>(),
            segment => segment.Title == "输出 0 个");
        Assert.Equal("没有产出。", Assert.Single(outputs.Values).Text);
    }

    [Fact(DisplayName = "已收口执行没有过程记录时给出空提示")]
    public void A_settled_execution_without_records_reports_an_empty_hint()
    {
        IReadOnlyList<PageSegment> segments = Detail().Segments(
            Task(Step("节点甲")),
            TaskSnapshots.Snapshot(7, ExecutionState.Succeeded),
            Now);

        PageSegment.Text records = Assert.Single(
            segments.OfType<PageSegment.Text>(),
            segment => segment.Title == "过程记录");
        Assert.Equal("没有过程记录。", Assert.Single(records.Lines).Text);
    }

    [Fact(DisplayName = "失败说明进入独立文本段并保留原始换行")]
    public void Failures_form_their_own_text_segment()
    {
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(7, ExecutionState.Failed) with
        {
            Failures = ["第一行\n第二行", "另一条"],
        };

        IReadOnlyList<PageSegment> segments = Detail().Segments(Task(Step("节点甲")), execution, Now);
        PageSegment.Text failures = Assert.Single(
            segments.OfType<PageSegment.Text>(),
            segment => segment.Title?.StartsWith("失败", StringComparison.Ordinal) == true);

        Assert.Equal("失败 2 条", failures.Title);
        Assert.Contains(failures.Lines, line => line.Text == "  第一行" && line.Tone == Tone.Error);
        Assert.Contains(failures.Lines, line => line.Text == "    第二行" && line.Tone == Tone.Error);
        Assert.Contains(failures.Lines, line => line.Text == "  另一条" && line.Tone == Tone.Error);
    }

    /// <summary>登记了固定提供者的执行详情构建器。</summary>
    private static ExecutionDetail Detail() => new(TestPresentations.Catalog(), new ProcessRecordPresentationCatalog());

    /// <summary>执行详情所属的任务快照，流程只有一个步骤。</summary>
    /// <param name="step">流程步骤。</param>
    private static TaskSnapshot Task(FlowStepView step) =>
        TaskSnapshots.With(1, TaskState.Running, [step], [TaskSnapshots.Snapshot(7)]);

    /// <summary>一个运行中的步骤，路径与标签取同一名字，执行号 7 记在它的执行列表里。</summary>
    /// <param name="path">步骤路径。</param>
    private static FlowStepView Step(string path) =>
        TaskSnapshots.Step(path, FlowItemState.Running, TaskSnapshots.Execution(7, ExecutionState.Running));
}