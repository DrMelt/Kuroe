using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;
using App = Kuroe.Application.Contract;
using CoreExecutionSnapshot = Kuroe.Kernel.Execution.Contract.State.ExecutionSnapshot;
using CoreTaskSnapshot = Kuroe.Kernel.TaskModel.Presentation.Contract.TaskSnapshot;

namespace Kuroe.Application.Tests;

/// <summary>核心快照到代码接口视图的映射：状态、流程、端口、执行与用量经解码目录转成中性视图。</summary>
public sealed class SnapshotMapperTests
{
    private static readonly ExecutorIdentity Executor = new("test.executor");

    [Fact(DisplayName = "已登记解码器的用量字段按契约键名提取")]
    public void UsageFieldsAreReadByContractKeys()
    {
        ExecutionReportDecoderCatalog decoders = new();
        decoders.Register(new ReportDecoder(Executor, ReportWithUsage));
        SnapshotMapper mapper = new(decoders);

        App.ExecutionSnapshot mapped = mapper.Execution(Execution());

        Assert.Equal(3, mapped.Usage.RequestCount);
        Assert.Equal(1, mapped.Usage.RequestsWithoutUsage);
        Assert.Equal(10, mapped.Usage.Tokens.Input);
        Assert.Equal(20, mapped.Usage.Tokens.Output);
        Assert.Equal(30, mapped.Usage.Tokens.Total);
        Assert.Equal(4, mapped.Usage.Tokens.CachedInput);
        Assert.Equal(2, mapped.Usage.Tokens.Reasoning);
        Assert.Equal(7, mapped.Usage.ContextTokens);
        Assert.NotNull(mapped.Report.Data);
        Assert.Equal(App.ExecutionReportPhase.Succeeded, mapped.Report.Data.Phase);
    }

    [Fact(DisplayName = "没有解码器时报告给出失败视图而用量取空")]
    public void MissingDecoderGivesFailedReportAndNoUsage()
    {
        SnapshotMapper mapper = new(new ExecutionReportDecoderCatalog());

        App.ExecutionSnapshot mapped = mapper.Execution(Execution());

        Assert.Null(mapped.Report.Data);
        Assert.NotEmpty(mapped.Report.Errors);
        Assert.Equal(0, mapped.Usage.RequestCount);
        Assert.Null(mapped.Usage.Tokens.Input);
        Assert.Equal(App.ExecutionState.Succeeded, mapped.State);
    }

    [Fact(DisplayName = "任务快照映射承载流程、待处理与开始文本且状态按名称对应")]
    public void TaskMappingCarriesViewPendingAndStartTexts()
    {
        SnapshotMapper mapper = new(new ExecutionReportDecoderCatalog());
        CoreTaskSnapshot task = new(
            new TaskId(1),
            "示例任务",
            new StartInputs([new StartInput(new PortName("目标"), "做点事")]),
            new FlowView(
                "默认",
                "graph",
                null,
                [new FlowPortView("目标", "Text", null) { Static = true }],
                [
                    new FlowStepView(
                        "节点甲",
                        "节点甲",
                        "Llm",
                        FlowItemState.Blocked,
                        [],
                        [],
                        [],
                        FlowStepView.DefaultMaxExecutions,
                        new ExecutorIdentity("test.executor")),
                ],
                [new FlowGroupView("整体", "整体", ["节点甲"]) { State = FlowItemState.Running }],
                new FlowImplementation("graph")),
            TaskState.Blocked,
            2,
            [new ProcessRecordEntry(
                DateTimeOffset.UnixEpoch,
                ProcessRecordLevel.Warning,
                "格式",
                "标签",
                "过程")],
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch)
        {
            Pending = [new Kernel.TaskModel.Presentation.Contract.PendingStepView(
                "节点甲",
                Kernel.TaskModel.Presentation.Contract.PendingStepKind.Approve,
                "要批准")],
            StartTexts = new FlowTexts(new Dictionary<PortName, string>
            {
                [new PortName("目标")] = "做点事",
            }),
            Executions = [Execution()],
        };

        App.TaskSnapshot mapped = mapper.Task(task);

        Assert.Equal(App.TaskState.Blocked, mapped.State);
        Assert.Equal("默认", mapped.View.Name);
        Assert.True(mapped.View.StartPorts[0].Static);
        Assert.Equal(App.FlowItemState.Blocked, mapped.View.Steps[0].State);
        Assert.Equal(App.FlowItemState.Running, mapped.View.Groups[0].State);
        Assert.Equal(App.PendingStepKind.Approve, mapped.Pending[0].Kind);
        Assert.Equal("要批准", mapped.Pending[0].Question);
        Assert.NotNull(mapped.StartTexts);
        Assert.Equal("做点事", mapped.StartTexts.Text(new App.PortName("目标")));
        Assert.Equal(App.ProcessRecordLevel.Warning, mapped.RecordEntries[0].Level);
        Assert.Equal("做点事", mapped.Inputs.Text(new App.PortName("目标")));
        Assert.Equal(App.ExecutionState.Succeeded, mapped.Executions[0].State);
        Assert.Equal(1, mapped.TotalSteps);
    }

    [Fact(DisplayName = "核心任务概要映射列表字段并按名称对应状态")]
    public void SummaryCarriesListFields()
    {
        Kernel.TaskModel.Presentation.Contract.TaskSummary task = new(
            new TaskId(2),
            "示例任务",
            "默认",
            TaskState.Done,
            1,
            2,
            3,
            1,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);

        App.TaskSummary summary = SnapshotMapper.Summary(task);

        Assert.Equal(new App.TaskId(2), summary.Id);
        Assert.Equal("示例任务", summary.Title);
        Assert.Equal("默认", summary.FlowName);
        Assert.Equal(App.TaskState.Done, summary.State);
        Assert.Equal(1, summary.LiveExecutions);
        Assert.Equal(2, summary.ProgressSteps);
        Assert.Equal(3, summary.TotalSteps);
        Assert.Equal(1, summary.PendingCount);
    }

    [Fact(DisplayName = "执行端口产出方与端口种类按名称对应")]
    public void ExecutionPortsMapByName()
    {
        SnapshotMapper mapper = new(new ExecutionReportDecoderCatalog());
        CoreExecutionSnapshot execution = Execution() with
        {
            Request = new Kernel.Execution.Contract.Request.ExecutionRequest(
                new ExecutionOwnerId("root"),
                new ExecutionStepId("节点甲"),
                Executor,
                [new ExecutionInputPort(new ExecutionPortName("输入"), ExecutionPortKind.Context, true, null)],
                [new ExecutionInputValue(new ExecutionPortName("输入"), "内容", "上游")],
                [
                    new ExecutionOutputPort(new ExecutionPortName("输出"), ExecutionPortKind.Signal, true, true)
                    {
                        Origin = ExecutionOutputOrigin.Executor,
                    },
                ]),
        };

        App.ExecutionSnapshot mapped = mapper.Execution(execution);

        Assert.Equal(App.ExecutionPortKind.Context, mapped.Request.InputPorts[0].Kind);
        Assert.Equal(App.ExecutionPortKind.Signal, mapped.Request.OutputPorts[0].Kind);
        Assert.Equal(App.ExecutionOutputOrigin.Executor, mapped.Request.OutputPorts[0].Origin);
        Assert.Equal("上游", mapped.Request.Inputs[0].Source);
    }

    private static CoreExecutionSnapshot Execution() =>
        new(
            new ExecutionId(7),
            new Kernel.Execution.Contract.Request.ExecutionRequest(
                new ExecutionOwnerId("root"),
                new ExecutionStepId("节点甲"),
                Executor,
                [],
                [],
                []),
            Kernel.Execution.Contract.State.ExecutionState.Succeeded,
            string.Empty,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            Kernel.Execution.Contract.Data.ExecutionData.Empty,
            new ExecutionOutputState(ExecutionOutputCache.Empty),
            null);

    private static ExecutionReportData ReportWithUsage() =>
        new(
            Executor,
            "llm",
            ExecutionReportPhase.Succeeded,
            [
                new ExecutionReportField(
                    App.ExecutionReportFields.Requests,
                    new ExecutionReportValue.Requests(3, 1)),
                new ExecutionReportField(
                    App.ExecutionReportFields.Tokens,
                    new ExecutionReportValue.Tokens(10, 20, 30, 4, 2)),
                new ExecutionReportField(
                    App.ExecutionReportFields.Context,
                    new ExecutionReportValue.Context(7)),
            ],
            null);

    private sealed class ReportDecoder(ExecutorIdentity executor, Func<ExecutionReportData> report) : IExecutionReportDecoder
    {
        public ExecutorIdentity Executor { get; } = executor;

        public ErrorOr<ExecutionReportData> Decode(CoreExecutionSnapshot snapshot) => report();
    }
}
