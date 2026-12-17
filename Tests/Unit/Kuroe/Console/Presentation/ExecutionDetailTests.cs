using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>执行详情的时间线：概要、输入取值、输出取值、执行器表现或 LLM 执行信息、LLM 消息块、失败说明与过程记录
/// 按次序给出，只有概要默认展开，其余项默认折叠，正文完整不截断，过程记录按发生顺序排列。</summary>
public sealed class ExecutionDetailTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 10, 0, TimeSpan.Zero);

    [Fact(DisplayName = "概要给出任务、节点、轮次、状态与起止耗时，正文完整")]
    public void SummaryStatesTheGeneralExecutionFactsWithoutTruncation()
    {
        string title = new('题', 120);
        TaskSnapshot task = Task(Step("节点甲")) with { Title = title };
        PageTimelineItem summary = Item(Detail().Segments(task, TaskSnapshots.Snapshot(7), Now), "summary");

        Assert.Equal("概要", summary.Header);
        Assert.True(summary.Expanded);
        Assert.Contains("节点甲", summary.Body, StringComparison.Ordinal);
        Assert.Contains("第 1 轮", summary.Body, StringComparison.Ordinal);
        Assert.Contains("状态", summary.Body, StringComparison.Ordinal);
        Assert.Contains(title, summary.Body, StringComparison.Ordinal);
        Assert.Contains("开始", summary.Body, StringComparison.Ordinal);
        Assert.Contains("结束", summary.Body, StringComparison.Ordinal);
        Assert.Contains("耗时", summary.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(Truncation.Mark, summary.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("模型", summary.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("请求次数", summary.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("token", summary.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("上下文", summary.Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行器数据来自表现目录，正文按文本形态完整展示")]
    public void ExecutorDataComesFromThePresentationCatalog()
    {
        PageTimelineItem executor = Item(
            Detail().Segments(Task(Step("节点甲")), TaskSnapshots.Snapshot(7), Now),
            "executor");

        Assert.Equal(TestPresentations.SectionOfPage.Title, executor.Header);
        Assert.Contains("阶段：成功", executor.Body, StringComparison.Ordinal);
        Assert.Contains("样例执行信息。", executor.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("\n\n", executor.Body, StringComparison.Ordinal);
        Assert.False(executor.Expanded);

        // 非模型节点的执行同样取表现段，不按节点种类分支
        Assert.Contains(
            "样例执行信息。",
            Item(Detail().Segments(Task(Step("节点甲") with { Kind = "Command" }), TaskSnapshots.Snapshot(7), Now), "executor").Body,
            StringComparison.Ordinal);
    }

    [Fact(DisplayName = "没有提供者时在执行器位置给出错误正文且保留通用项")]
    public void AMissingProviderReportsAnErrorItem()
    {
        ExecutionDetail detail = new(new ExecutionPresentationCatalog());
        IReadOnlyList<PageSegment> segments =
            detail.Segments(Task(Step("节点甲")), TaskSnapshots.Snapshot(7), Now);

        PageTimelineItem executor = Item(segments, "executor");
        Assert.Equal("执行器表现", executor.Header);
        Assert.Equal(Tone.Error, executor.HeaderTone);
        Assert.False(string.IsNullOrWhiteSpace(executor.Body));
        Assert.Contains("节点甲", Item(segments, "summary").Body, StringComparison.Ordinal);
        Assert.Equal("输入取值 0 条", Item(segments, "inputs").Header);
        Assert.Equal("输出 0 个", Item(segments, "outputs").Header);
    }

    [Fact(DisplayName = "时间线按概要、输入、输出、执行器表现、失败与过程记录的次序给出")]
    public void TheItemsFollowTheDocumentedOrder()
    {
        TaskSnapshot task = TaskWithRecords(Step("节点甲"), []);
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(7, ExecutionState.Failed) with
        {
            Failures = [new ExecutionFailure("Test.Failure", "失败一")],
        };

        IReadOnlyList<PageSegment> segments = Detail().Segments(task, execution, Now);
        IReadOnlyList<PageTimelineItem> items = Items(segments);

        Assert.Equal($"execution:{task.Id.Value}:7:timeline", Assert.IsType<PageSegment.Timeline>(Assert.Single(segments)).Key);
        Assert.Equal(["summary", "inputs", "outputs", "executor", "failures", "records-empty"],
            items.Select(item => item.Key));
        Assert.Equal("失败 1 条", items[4].Header);
        Assert.Equal("过程记录 0 条", items[5].Header);
    }

    [Fact(DisplayName = "执行详情只有概要默认展开，其余各项默认折叠")]
    public void OnlyTheSummaryStartsExpanded()
    {
        ExecutionSnapshot baseExecution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Failed,
            [new ExecutionInputValue(new ExecutionPortName("任务"), "内容", "来源")]);
        ExecutionSnapshot execution = baseExecution with
        {
            Request = baseExecution.Request with
            {
                InputPorts =
                [
                    new ExecutionInputPort(
                        new ExecutionPortName("任务"),
                        ExecutionPortKind.Text,
                        true,
                        null,
                        "任务内容"),
                ],
            },
            Failures = [new ExecutionFailure("Test.Failure", "失败一")],
        };
        TaskSnapshot task = TaskWithRecords(
            Step("节点甲"),
            [
                new ProcessRecordEntry(
                    Now,
                    ProcessRecordLevel.Information,
                    "思考",
                    "记录",
                    new ExecutionId(7)),
            ]);

        IReadOnlyList<PageTimelineItem> items = Items(
            new ExecutionDetail(TestPresentations.MessageCatalog()).Segments(task, execution, Now));

        Assert.Contains(items, item => item.Key == "inputs");
        Assert.Contains(items, item => item.Key == "outputs");
        Assert.Contains(items, item => item.Key == "executor");
        Assert.Contains(items, item => item.Key.StartsWith("input-message:", StringComparison.Ordinal));
        Assert.Contains(items, item => item.Key == "failures");
        Assert.Contains(items, item => item.Key.StartsWith("record:", StringComparison.Ordinal));
        Assert.Equal(["summary"], items.Where(item => item.Expanded).Select(item => item.Key));
    }

    [Fact(DisplayName = "输入取值按端口、类型、来源与分段组织，完整内容都保留")]
    public void InputsKeepPortTypeSourcePartsAndTheFullValue()
    {
        string longText = new('值', 200);
        ExecutionSnapshot baseExecution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Running,
            [
                new ExecutionInputValue(new ExecutionPortName("目标"), longText, "静态")
                {
                    Parts =
                    [
                        new ExecutionValuePart(longText, "静态"),
                        new ExecutionValuePart("第二段", "上游甲"),
                    ],
                },
                new ExecutionInputValue(new ExecutionPortName("仓库"), "路径", "绑定"),
            ]);
        ExecutionSnapshot execution = baseExecution with
        {
            Request = baseExecution.Request with
            {
                InputPorts =
                [
                    new ExecutionInputPort(new ExecutionPortName("目标"), ExecutionPortKind.Text, true, null),
                    new ExecutionInputPort(new ExecutionPortName("仓库"), ExecutionPortKind.Text, true, null),
                ],
            },
        };

        PageTimelineItem inputs = Item(Detail().Segments(Task(Step("节点甲")), execution, Now), "inputs");

        Assert.Equal("输入取值 2 条", inputs.Header);
        Assert.Contains("[1] 端口  目标", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("类型", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("Text", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("分段", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("[1] 来源  静态", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("[2] 来源  上游甲", inputs.Body, StringComparison.Ordinal);
        Assert.Contains(longText, inputs.Body, StringComparison.Ordinal);
        Assert.Contains("[2] 端口  仓库", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("绑定", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("路径", inputs.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(Truncation.Mark, inputs.Body, StringComparison.Ordinal);
        Assert.False(inputs.Expanded);
    }

    [Fact(DisplayName = "消息呈现方式把 LLM 输入拆成实际上下文消息")]
    public void MessagePresentationRendersActualContextMessages()
    {
        ExecutionSnapshot baseExecution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Running,
            [
                new ExecutionInputValue(new ExecutionPortName("任务"), "# 全量文档检查", "流程开始端口"),
                new ExecutionInputValue(new ExecutionPortName("上下文"), "上下文一", "上游"),
                new ExecutionInputValue(new ExecutionPortName("触发信号"), string.Empty, "上游"),
            ]);
        ExecutionSnapshot execution = baseExecution with
        {
            Request = baseExecution.Request with
            {
                InputPorts =
                [
                    new ExecutionInputPort(
                        new ExecutionPortName("任务"),
                        ExecutionPortKind.Text,
                        true,
                        null,
                        "任务内容"),
                    new ExecutionInputPort(
                        new ExecutionPortName("上下文"),
                        ExecutionPortKind.Context,
                        false,
                        null,
                        "历史上下文"),
                    new ExecutionInputPort(
                        new ExecutionPortName("触发信号"),
                        ExecutionPortKind.Signal,
                        false,
                        null),
                ],
            },
        };

        IReadOnlyList<PageTimelineItem> items = Items(
            new ExecutionDetail(TestPresentations.MessageCatalog()).Segments(Task(Step("节点甲")), execution, Now));
        IReadOnlyList<PageTimelineItem> messages = [.. items.Where(item =>
            item.Key.StartsWith("input-message:", StringComparison.Ordinal))];

        Assert.Equal(
            [
                "summary",
                "inputs",
                "outputs",
                "executor",
                "input-message:1:上下文",
                "input-message:0:任务",
                "records-empty",
            ],
            items.Select(item => item.Key));

        PageTimelineItem inputs = Assert.Single(items, item => item.Key == "inputs");
        Assert.Equal("输入取值 3 条", inputs.Header);
        Assert.Contains("[1] 端口  任务", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("# 全量文档检查", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("上下文一", inputs.Body, StringComparison.Ordinal);
        Assert.Contains("[3] 端口  触发信号", inputs.Body, StringComparison.Ordinal);
        Assert.False(inputs.Expanded);

        Assert.Equal(2, messages.Count);
        Assert.Equal("上下文", messages[0].Header);
        Assert.Contains("输入端口「上下文」：历史上下文", messages[0].Body, StringComparison.Ordinal);
        Assert.Contains("上下文一", messages[0].Body, StringComparison.Ordinal);
        Assert.False(messages[0].Expanded);
        Assert.Equal("任务", messages[1].Header);
        Assert.Contains("输入端口「任务」：任务内容", messages[1].Body, StringComparison.Ordinal);
        Assert.Contains("# 全量文档检查", messages[1].Body, StringComparison.Ordinal);
        Assert.DoesNotContain("类型", messages[0].Body, StringComparison.Ordinal);
        Assert.DoesNotContain("分段", messages[0].Body, StringComparison.Ordinal);
        Assert.DoesNotContain(Truncation.Mark, messages[0].Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "同一输入端口的多条消息标题带序号")]
    public void DuplicateInputPortsNumberMessageTitles()
    {
        ExecutionSnapshot baseExecution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Running,
            [
                new ExecutionInputValue(new ExecutionPortName("任务"), "一", "来源"),
                new ExecutionInputValue(new ExecutionPortName("任务"), "二", "来源"),
            ]);
        ExecutionSnapshot execution = baseExecution with
        {
            Request = baseExecution.Request with
            {
                InputPorts =
                [
                    new ExecutionInputPort(
                        new ExecutionPortName("任务"),
                        ExecutionPortKind.Text,
                        true,
                        null,
                        "任务内容"),
                ],
            },
        };

        IReadOnlyList<PageTimelineItem> messages = [.. Items(
            new ExecutionDetail(TestPresentations.MessageCatalog()).Segments(Task(Step("节点甲")), execution, Now))
            .Where(item => item.Key.StartsWith("input-message:", StringComparison.Ordinal))];

        Assert.Equal(2, messages.Count);
        Assert.Equal("任务 1", messages[0].Header);
        Assert.Equal("任务 2", messages[1].Header);
        Assert.Contains("输入端口「任务」：任务内容", messages[0].Body, StringComparison.Ordinal);
        Assert.Contains("输入端口「任务」：任务内容", messages[1].Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "输出取值按端口、类型、触发位、产出方与分段组织，完整内容都保留")]
    public void OutputsKeepPortKindTriggerOriginPartsAndTheFullValue()
    {
        ExecutionPortName port = new("结论");
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Succeeded,
            outputs: [new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)]) with
        {
            Outputs = new ExecutionOutputState(
                ExecutionOutputCache.Empty.WriteTo(
                    ExecutionOutputOrigin.Contract,
                    [
                        new ExecutionOutputValue(port, "完成")
                        {
                            Fires = true,
                            Parts =
                            [
                                new ExecutionValuePart("第一段", "上游甲"),
                                new ExecutionValuePart("第二段", "上游乙"),
                            ],
                        },
                    ])),
        };

        PageTimelineItem outputs = Item(Detail().Segments(Task(Step("节点甲")), execution, Now), "outputs");

        Assert.Equal("输出 1 个", outputs.Header);
        Assert.Contains("契约端口", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("[1] 端口  结论", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("类型", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("Text", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("触发", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("是", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("产出方", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("契约", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("分段", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("[1] 来源  上游甲", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("[2] 来源  上游乙", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("第一段", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("第二段", outputs.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(Truncation.Mark, outputs.Body, StringComparison.Ordinal);
        Assert.False(outputs.Expanded);
    }

    [Fact(DisplayName = "没有产出时给完整提示")]
    public void NoOutputProducesAHintBody()
    {
        PageTimelineItem outputs = Item(
            Detail().Segments(Task(Step("节点甲")), TaskSnapshots.Snapshot(7), Now),
            "outputs");

        Assert.Equal("输出 0 个", outputs.Header);
        Assert.Equal("没有产出。", outputs.Body);
        Assert.False(outputs.Expanded);
    }

    [Fact(DisplayName = "没有产出时仍给出契约端口与未交回端口")]
    public void NoOutputStillShowsContractPortStatus()
    {
        ExecutionPortName port = new("结论");
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(
            7,
            ExecutionState.Running,
            outputs: [new ExecutionOutputPort(port, ExecutionPortKind.Text, true, true)]);

        PageTimelineItem outputs = Item(Detail().Segments(Task(Step("节点甲")), execution, Now), "outputs");

        Assert.Equal("输出 0 个", outputs.Header);
        Assert.Contains("契约端口", outputs.Body, StringComparison.Ordinal);
        Assert.False(outputs.Expanded);
        Assert.Contains("未交回端口", outputs.Body, StringComparison.Ordinal);
        Assert.Contains("没有产出。", outputs.Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "失败说明进入独立项，保留完整换行并默认折叠")]
    public void FailuresFormAFullItem()
    {
        ExecutionSnapshot execution = TaskSnapshots.Snapshot(7, ExecutionState.Failed) with
        {
            Failures =
            [
                new ExecutionFailure("Test.Failure", "第一行\n第二行"),
                new ExecutionFailure("Test.Failure", "另一条"),
            ],
        };

        PageTimelineItem failures = Item(Detail().Segments(Task(Step("节点甲")), execution, Now), "failures");

        Assert.Equal("失败 2 条", failures.Header);
        Assert.False(failures.Expanded);
        Assert.Equal(Tone.Error, failures.HeaderTone);
        Assert.Contains("第一行", failures.Body, StringComparison.Ordinal);
        Assert.Contains("  第二行", failures.Body, StringComparison.Ordinal);
        Assert.Contains("另一条", failures.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(Truncation.Mark, failures.Body, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "过程记录按发生顺序给出完整原文，只取该执行的条目")]
    public void RecordsFollowTheOriginalOrderAndKeepFullText()
    {
        string longText = new('记', 300);
        ProcessRecordEntry first = new(
            Now.AddSeconds(-2), ProcessRecordLevel.Information, "思考", longText, new ExecutionId(7));
        ProcessRecordEntry other = new(
            Now.AddSeconds(-1), ProcessRecordLevel.Information, "工具", "别的执行", new ExecutionId(8));
        ProcessRecordEntry second = new(
            Now, ProcessRecordLevel.Warning, "回复", "完成", new ExecutionId(7));
        TaskSnapshot task = TaskWithRecords(Step("节点甲"), [first, other, second]);

        IReadOnlyList<PageTimelineItem> records = [.. Items(
            Detail().Segments(task, TaskSnapshots.Snapshot(7), Now)).Where(item => item.Key.StartsWith("record:", StringComparison.Ordinal))];

        Assert.Equal(2, records.Count);
        Assert.Contains("#0", records[0].Header, StringComparison.Ordinal);
        Assert.Contains("思考", records[0].Header, StringComparison.Ordinal);
        Assert.Equal(longText, records[0].Body);
        Assert.False(records[0].Expanded);
        Assert.Contains("#2", records[1].Header, StringComparison.Ordinal);
        Assert.Contains("警告", records[1].Header, StringComparison.Ordinal);
        Assert.Equal("完成", records[1].Body);
        Assert.Equal(Tone.Warning, records[1].HeaderTone);
    }

    [Fact(DisplayName = "已收口执行没有记录时给出空提示项")]
    public void ASettledExecutionWithoutRecordsReportsAnEmptyItem()
    {
        PageTimelineItem empty = Item(
            Detail().Segments(Task(Step("节点甲")), TaskSnapshots.Snapshot(7, ExecutionState.Succeeded), Now),
            "records-empty");

        Assert.Equal("过程记录 0 条", empty.Header);
        Assert.Equal("没有过程记录。", empty.Body);
        Assert.False(empty.Expanded);
    }

    /// <summary>登记了固定提供者的执行详情构建器。</summary>
    private static ExecutionDetail Detail() => new(TestPresentations.Catalog());

    /// <summary>执行详情所属的任务快照，流程只有一个步骤。</summary>
    /// <param name="step">流程步骤。</param>
    private static TaskSnapshot Task(FlowStepView step) => TaskWithRecords(step, []);

    /// <summary>带记录的任务快照。</summary>
    /// <param name="step">流程步骤。</param>
    /// <param name="records">任务过程记录。</param>
    private static TaskSnapshot TaskWithRecords(FlowStepView step, IReadOnlyList<ProcessRecordEntry> records) =>
        TaskSnapshots.With(1, TaskState.Running, [step], [TaskSnapshots.Snapshot(7)]) with
        {
            RecordEntries = records,
        };

    /// <summary>一个运行中的步骤，路径与标签取同一名字，执行号 7 记在它的执行列表里。</summary>
    /// <param name="path">步骤路径。</param>
    private static FlowStepView Step(string path) =>
        TaskSnapshots.Step(path, FlowItemState.Running, TaskSnapshots.Execution(7, ExecutionState.Running));

    /// <summary>时间线项，按段序展开。</summary>
    /// <param name="segments">页面段。</param>
    private static IReadOnlyList<PageTimelineItem> Items(IEnumerable<PageSegment> segments) =>
        PageViews.TimelineItems(segments);

    /// <summary>按稳定标识取一个时间线项。</summary>
    /// <param name="segments">页面段。</param>
    /// <param name="key">项的稳定标识。</param>
    private static PageTimelineItem Item(IEnumerable<PageSegment> segments, string key) =>
        Assert.Single(Items(segments), item => item.Key == key);
}
