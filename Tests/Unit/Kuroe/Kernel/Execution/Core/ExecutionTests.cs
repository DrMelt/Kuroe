using ErrorOr;
using Kuroe.TestSupport;
using Xunit;
using NeutralExecution = Kuroe.Kernel.Execution.ExecutionInstance;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Execution.Contract.Data;

namespace Kuroe.Kernel.Execution.Tests;

/// <summary>执行核心的状态机：启动、契约产出、收口时序、中断与存档恢复。</summary>
public sealed class ExecutionTests
{
    [Fact(DisplayName = "标记运行只通知一次并记录开始")]
    public void MarkRunningNotifiesOnceAndRecordsStart()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        int started = 0;
        unit.Started += () => started++;

        unit.MarkRunning();
        unit.MarkRunning();

        Assert.Equal(ExecutionState.Running, unit.State);
        Assert.Equal(1, started);
        Assert.NotNull(unit.Snapshot().StartedAt);
    }

    [Fact(DisplayName = "提交的输出在成功后保留")]
    public void SubmittedOutputsSurviveSuccess()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = new(
            new ExecutionId(1),
            Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)),
            TestTime.Clock());
        ErrorOr<ExecutionStatus> submitted = new ExecutionRequestEntry(unit)
            .SubmitOutputs([new ExecutionOutputValue(port, "结果")]);
        Assert.False(submitted.IsError, submitted.FirstError.Description);

        unit.MarkSucceeded();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Succeeded, snapshot.State);
        Assert.Equal("结果", snapshot.Contract.Outputs![port].Text);
        Assert.Equal(ExecutionOutputKind.Ports, snapshot.Output?.Kind);
    }

    [Fact(DisplayName = "上报无法完成后不能交回端口，撤回后可以交回并成功收口")]
    public void CannotCompleteBlocksOutputsUntilWithdrawn()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = new(
            new ExecutionId(1),
            Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)),
            TestTime.Clock());
        ExecutionRequestEntry requests = new(unit);
        unit.MarkRunning();

        Assert.False(requests.ReportCannotComplete("缺少资料").IsError);

        ErrorOr<ExecutionStatus> blocked = requests.SubmitOutputs([new ExecutionOutputValue(port, "结果")]);
        blocked.AssertErrorCode(ExecutionCoreErrorCodes.ToolArgument);
        Assert.Contains("撤回", blocked.FirstError.Description, StringComparison.Ordinal);

        ErrorOr<ExecutionStatus> withdrawn = requests.WithdrawCannotComplete();
        Assert.False(withdrawn.IsError, withdrawn.FirstError.Description);
        Assert.Null(withdrawn.Value.CannotComplete);

        ErrorOr<ExecutionStatus> submitted = requests.SubmitOutputs([new ExecutionOutputValue(port, "结果")]);
        Assert.False(submitted.IsError, submitted.FirstError.Description);
        Assert.Empty(submitted.Value.OutstandingOutputs);

        unit.MarkSucceeded();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Succeeded, snapshot.State);
        Assert.Equal(ExecutionOutputKind.Ports, snapshot.Output?.Kind);
    }

    [Fact(DisplayName = "没有上报时撤回返回错误")]
    public void WithdrawWithoutAReportReturnsAnError()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        unit.MarkRunning();

        ErrorOr<ExecutionStatus> withdrawn = new ExecutionRequestEntry(unit).WithdrawCannotComplete();

        withdrawn.AssertErrorCode(ExecutionCoreErrorCodes.ToolArgument);
        Assert.Contains("没有上报无法完成", withdrawn.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "已交回端口后不能上报无法完成")]
    public void ReportingAfterOutputsWereSubmittedIsRejected()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = new(
            new ExecutionId(1),
            Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)),
            TestTime.Clock());
        ExecutionRequestEntry requests = new(unit);
        unit.MarkRunning();
        Assert.False(requests.SubmitOutputs([new ExecutionOutputValue(port, "结果")]).IsError);

        ErrorOr<ExecutionStatus> reported = requests.ReportCannotComplete("缺少资料");

        reported.AssertErrorCode(ExecutionCoreErrorCodes.ToolArgument);
        Assert.Contains("不能上报无法完成", reported.FirstError.Description, StringComparison.Ordinal);
        Assert.Null(unit.Snapshot().Contract.CannotComplete);
    }

    [Fact(DisplayName = "以无法完成收口的执行记为失败且不带产出")]
    public void ACannotCompleteExecutionSettlesAsFailedWithoutOutput()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        unit.MarkRunning();
        Assert.False(new ExecutionRequestEntry(unit).ReportCannotComplete("缺少资料").IsError);

        unit.SettleOutput();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Null(snapshot.Output);
        Assert.Equal("缺少资料", snapshot.Contract.CannotComplete?.Reason);
        Assert.Contains(
            snapshot.Failures,
            failure => failure.Code == ExecutionErrorCodes.CannotComplete
                && failure.Message == "模型报告无法完成：缺少资料");
    }

    [Fact(DisplayName = "无法完成收口跳过完整性与规则判定")]
    public void ACannotCompleteSettlementSkipsCompletenessAndRules()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = Live(
            Rules(
                Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                }),
                new ExecutionRuleName("成稿"),
                new ExecutionExpression.Port(port, ExecutionTriggerState.Fired)));
        Assert.False(new ExecutionRequestEntry(unit).ReportCannotComplete("缺少资料").IsError);

        unit.SettleOutput();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Null(snapshot.Output);
        Assert.Equal([ExecutionContractRules.CannotCompleteFailure(new CannotCompleteReport("缺少资料"))], snapshot.Failures);
    }

    [Fact(DisplayName = "分次提交的端口合并进本轮契约")]
    public void OutputsSubmittedInPartsAreMerged()
    {
        ExecutionPortName conclusion = new("结论");
        ExecutionPortName reason = new("理由");
        NeutralExecution unit = new(
            new ExecutionId(1),
            Request(
                new ExecutionOutputPort(conclusion, ExecutionPortKind.Text, true, false),
                new ExecutionOutputPort(reason, ExecutionPortKind.Text, true, false)),
            TestTime.Clock());
        ExecutionRequestEntry requests = new(unit);

        ErrorOr<ExecutionStatus> first = requests.SubmitOutputs([new ExecutionOutputValue(conclusion, "结论产出")]);
        Assert.False(first.IsError, first.FirstError.Description);
        Assert.Contains(reason, first.Value.OutstandingOutputs);

        ErrorOr<ExecutionStatus> second = requests.SubmitOutputs([new ExecutionOutputValue(reason, "理由产出")]);
        Assert.False(second.IsError, second.FirstError.Description);
        Assert.Empty(second.Value.OutstandingOutputs);

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal("结论产出", snapshot.Contract.Outputs![conclusion].Text);
        Assert.Equal("理由产出", snapshot.Contract.Outputs[reason].Text);
    }

    [Fact(DisplayName = "再次提交只覆盖给出的端口")]
    public void ResubmittedOutputsOverrideOnlyGivenPorts()
    {
        ExecutionPortName conclusion = new("结论");
        ExecutionPortName reason = new("理由");
        NeutralExecution unit = new(
            new ExecutionId(1),
            Request(
                new ExecutionOutputPort(conclusion, ExecutionPortKind.Text, true, false),
                new ExecutionOutputPort(reason, ExecutionPortKind.Text, true, false)),
            TestTime.Clock());
        ExecutionRequestEntry requests = new(unit);

        Assert.False(requests.SubmitOutputs(
            [new ExecutionOutputValue(conclusion, "旧结论"), new ExecutionOutputValue(reason, "理由产出")]).IsError);

        ErrorOr<ExecutionStatus> overwritten = requests.SubmitOutputs([new ExecutionOutputValue(conclusion, "新结论")]);
        Assert.False(overwritten.IsError, overwritten.FirstError.Description);
        Assert.Empty(overwritten.Value.OutstandingOutputs);

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal("新结论", snapshot.Contract.Outputs![conclusion].Text);
        Assert.Equal("理由产出", snapshot.Contract.Outputs[reason].Text);
    }

    [Fact(DisplayName = "中断后收口记录原因")]
    public void InterruptThenSettleRecordsReason()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        unit.MarkRunning();

        unit.Interrupt("任务终止。");
        unit.MarkInterrupted();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Interrupted, snapshot.State);
        Assert.Contains(
            snapshot.Failures,
            failure => failure.Code == ExecutionErrorCodes.Interrupted && failure.Message == "任务终止。");
    }

    /// <summary>按存档状态重建一次执行，默认按成功收口。</summary>
    private static NeutralExecution Restored(
        ExecutionRequest request,
        ExecutionOutputState outputs,
        ExecutionState state = ExecutionState.Succeeded) =>
        NeutralExecution.Restore(
            new ExecutionId(1),
            request,
            DateTimeOffset.UnixEpoch,
            state,
            "完成",
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            ExecutionData.Initial,
            outputs,
            null,
            TestTime.Clock());

    [Fact(DisplayName = "恢复运行中状态标记为已中断")]
    public void RestoringALiveStateMarksInterrupted()
    {
        NeutralExecution unit = NeutralExecution.Restore(
            new ExecutionId(1),
            Request(),
            DateTimeOffset.UnixEpoch,
            ExecutionState.Running,
            "执行中",
            DateTimeOffset.UnixEpoch,
            null,
            [],
            ExecutionData.Initial,
            ExecutionOutputState.Empty,
            null,
            TestTime.Clock());

        Assert.Equal(ExecutionState.Interrupted, unit.State);
        Assert.Contains(
            unit.Snapshot().Failures,
            failure => failure.Code == ExecutionErrorCodes.Uncollected && failure.Message == "进程退出前未收口。");
    }

    [Fact(DisplayName = "恢复保留输出状态的两段并保留无法完成上报")]
    public void RestoringKeepsBothOutputSectionsAndTheReport()
    {
        ExecutionPortName contract = new("结论");
        ExecutionPortName executor = new("固定");
        ExecutionOutputState outputs = new(
            ExecutionOutputCache.Empty
                .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(contract, "契约产出")])
                .WriteTo(ExecutionOutputOrigin.Executor, [new ExecutionOutputValue(executor, "执行器产出")]),
            new CannotCompleteReport("缺少资料"));

        NeutralExecution unit = Restored(
            Request(
                new ExecutionOutputPort(executor, ExecutionPortKind.Text, false, false)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                },
                new ExecutionOutputPort(contract, ExecutionPortKind.Text, true, false)),
            outputs);

        ExecutionSnapshot snapshot = unit.Snapshot();
        ExecutionOutputState restored = snapshot.Outputs;
        Assert.Equal("契约产出", restored.Outputs.ContractOutputs[contract].Text);
        Assert.Equal("执行器产出", restored.Outputs.ExecutorOutputs[executor].Text);
        Assert.Equal("缺少资料", restored.CannotComplete?.Reason);
        Assert.Equal("缺少资料", snapshot.Contract.CannotComplete?.Reason);
    }

    [Fact(DisplayName = "恢复后的最终产出由输出状态与执行请求端口计算")]
    public void ARestoredExecutionAssemblesItsOutputFromTheOutputState()
    {
        ExecutionPortName executor = new("固定");
        ExecutionPortName contract = new("结论");
        ExecutionOutputState outputs = new(
            ExecutionOutputCache.Empty
                .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(contract, "契约产出")])
                .WriteTo(ExecutionOutputOrigin.Executor, [new ExecutionOutputValue(executor, "执行器产出")]));

        NeutralExecution unit = Restored(
            Request(
                new ExecutionOutputPort(executor, ExecutionPortKind.Text, false, false)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                },
                new ExecutionOutputPort(contract, ExecutionPortKind.Text, true, false)),
            outputs);

        ExecutionOutput? output = unit.Output;
        Assert.NotNull(output);
        Assert.Equal([executor, contract], output.Values.Select(value => value.Port));
        Assert.Equal("执行器产出", output.Values[0].Text);
        Assert.Equal("契约产出", output.Values[1].Text);
    }

    [Fact(DisplayName = "未成功的恢复执行没有最终产出")]
    public void ARestoredFailedExecutionHasNoOutput()
    {
        ExecutionPortName contract = new("结论");
        ExecutionOutputState outputs = new(
            ExecutionOutputCache.Empty.WriteTo(
                ExecutionOutputOrigin.Contract,
                [new ExecutionOutputValue(contract, "契约产出")]));

        NeutralExecution unit = Restored(
            Request(new ExecutionOutputPort(contract, ExecutionPortKind.Text, true, false)),
            outputs,
            ExecutionState.Failed);

        Assert.Null(unit.Output);
        Assert.Equal("契约产出", unit.Contract.Outputs![contract].Text);
    }

    [Fact(DisplayName = "从存档恢复后继续不继承执行器段")]
    public void ContinuingFromARestoredExecutionCopiesTheContractSectionOnly()
    {
        ExecutionPortName contract = new("结论");
        ExecutionPortName executor = new("固定");
        ExecutionRequest request = Request(
            new ExecutionOutputPort(contract, ExecutionPortKind.Text, true, false),
            new ExecutionOutputPort(executor, ExecutionPortKind.Text, false, false)
            {
                Origin = ExecutionOutputOrigin.Executor,
            });
        ExecutionOutputState outputs = new(
            ExecutionOutputCache.Empty
                .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(contract, "契约产出")])
                .WriteTo(ExecutionOutputOrigin.Executor, [new ExecutionOutputValue(executor, "执行器产出")]));
        NeutralExecution source = Restored(request, outputs);

        NeutralExecution target = new(new ExecutionId(2), request, TestTime.Clock());
        target.ContinueFrom(source);

        ExecutionSnapshot inherited = target.Snapshot();
        Assert.Equal(new ExecutionId(1), inherited.ContinuedFrom);
        Assert.Equal("契约产出", inherited.Contract.Outputs![contract].Text);
        Assert.DoesNotContain(executor, inherited.Contract.Outputs.Keys);
        Assert.Empty(inherited.Outputs.Outputs.ExecutorOutputs);
    }

    [Fact(DisplayName = "运行拒绝与请求不匹配的目标")]
    public async Task RunRejectsATargetThatDoesNotMatchTheRequest()
    {
        ExecutionRuntime runtime = new(new ExecutionDispatcher(), TestTime.Clock());
        IExecution execution = runtime.Create(new ExecutionId(1), Request());
        ExecutionInvocation invocation = new(
            new ExecutionStepId("其他"),
            new ExecutorIdentity("test.executor"),
            new UnusedFactory(),
            EmptyExecutionParameters.Instance);

        ErrorOr<Success> result = await runtime.RunAsync(
            execution,
            invocation);

        result.AssertErrorCode(ExecutionErrorCodes.Dispatch);
        Assert.Equal(ExecutionState.Failed, execution.State);
    }

    [Fact(DisplayName = "运行拒绝执行器身份不一致的目标")]
    public async Task RunRejectsATargetWithADifferentExecutor()
    {
        ExecutionRuntime runtime = new(new ExecutionDispatcher(), TestTime.Clock());
        IExecution execution = runtime.Create(new ExecutionId(1), Request());
        ExecutionInvocation invocation = new(
            new ExecutionStepId("节点"),
            new ExecutorIdentity("其他执行器"),
            new UnusedFactory(),
            EmptyExecutionParameters.Instance);

        ErrorOr<Success> result = await runtime.RunAsync(
            execution,
            invocation);

        result.AssertErrorCode(ExecutionErrorCodes.Dispatch);
        Assert.Contains("不一致", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Equal(ExecutionState.Failed, execution.State);
    }

    [Fact(DisplayName = "恢复的执行器身份取自请求")]
    public void ARestoredExecutionKeepsTheRequestExecutor()
    {
        NeutralExecution unit = NeutralExecution.Restore(
            new ExecutionId(1),
            Request(),
            DateTimeOffset.UnixEpoch,
            ExecutionState.Succeeded,
            "完成",
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            ExecutionData.Initial,
            ExecutionOutputState.Empty,
            null,
            TestTime.Clock());

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal("test.executor", snapshot.Request.Executor.Value);
        Assert.False(snapshot.Data.IsReportRecorded);
        Assert.Equal(ExecutionData.NotRecordedReportFormat, snapshot.Data.Report!.Format);
    }

    private static ExecutionRequest Request(params ExecutionOutputPort[] ports) =>
        new(
            new ExecutionOwnerId("任务"),
            new ExecutionStepId("节点"),
            new ExecutorIdentity("test.executor"),
            [],
            [],
            ports);

    [Fact(DisplayName = "过程记录写入记录入口且进度进入快照")]
    public void RecordEntriesContentAndProgressReachTheSnapshot()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        TestRecordWriter recordWriter = new();
        unit.AttachRecordWriter(recordWriter);
        unit.MarkRunning();

        recordWriter.AppendContent("test.reply.v1", "回复", "增量");
        ProcessRecordEntry entry = new(DateTimeOffset.UnixEpoch, ProcessRecordLevel.Information, "工具", "记录");
        recordWriter.Entry(entry);
        recordWriter.Progress("调用工具");

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Contains(entry, recordWriter.Entries);
        Assert.Equal("调用工具", snapshot.Progress);
    }

    [Fact(DisplayName = "自定义数据来源跟随到收口")]
    public void DataSourceIsFollowedUntilSettled()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        TestDataSource reader = new();
        reader.Publish(new ExecutionData(new ExecutionPayload("test.data.v1", """{"requests":1}""")));

        unit.AttachDataSource(reader);

        Assert.Equal(reader.Data.Custom, unit.Snapshot().Data.Custom);

        ExecutionPayload settled = new("test.data.v1", """{"requests":2}""");
        reader.Publish(new ExecutionData(settled, new ExecutionPayload("test", "data")));
        unit.SettleData(reader);
        reader.Publish(new ExecutionData(new ExecutionPayload("test.data.v1", """{"requests":3}""")));

        Assert.Equal(settled, unit.Snapshot().Data.Custom);
        Assert.Equal(new ExecutionPayload("test", "data"), unit.Snapshot().Data.Restore);
    }

    [Fact(DisplayName = "附加执行数据来源时核对执行器身份")]
    public void AttachingADataSourceFromAnotherExecutorIsRejected()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        TestDataSource reader = new(new ExecutorIdentity("other.executor"));

        Assert.Throws<InvalidOperationException>(() => unit.AttachDataSource(reader));
    }

    [Fact(DisplayName = "数据来源变化转发到快照与变更通知")]
    public void DataSourceChangesReachTheSnapshotAndChangedEvent()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        TestDataSource reader = new();
        int changed = 0;
        unit.Changed += () => changed++;
        unit.AttachDataSource(reader);
        int attached = changed;

        ExecutionPayload custom = new("test.data.v1", """{"requests":1}""");
        reader.Publish(new ExecutionData(custom));

        Assert.Equal(custom, unit.Snapshot().Data.Custom);
        Assert.Equal(attached + 1, changed);
    }

    [Fact(DisplayName = "未附加或已解除的来源不写入执行数据")]
    public void UnattachedOrDetachedSourcesAreNotSettled()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        TestDataSource attached = new();
        TestDataSource other = new();
        unit.AttachDataSource(attached);
        unit.SettleData(attached);

        unit.SettleData(other);
        other.Publish(new ExecutionData(new ExecutionPayload("test.data.v1", """{"requests":2}""")));

        Assert.Null(unit.Snapshot().Data.Custom);
    }

    [Fact(DisplayName = "成功之后保留恢复数据")]
    public void RestoreDataIsKeptAfterSuccess()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        TestDataSource reader = new();
        reader.Publish(new ExecutionData(Restore: new ExecutionPayload("test", "data")));

        unit.AttachDataSource(reader);
        unit.MarkRunning();
        unit.MarkSucceeded();
        unit.SettleData(reader);

        Assert.Equal(new ExecutionPayload("test", "data"), unit.Snapshot().Data.Restore);
    }

    [Fact(DisplayName = "开始事件只触发一次")]
    public void StartedEventFiresOnce()
    {
        NeutralExecution unit = new(new ExecutionId(1), Request(), TestTime.Clock());
        int started = 0;
        unit.Started += () => started++;

        unit.MarkRunning();
        unit.MarkRunning();

        Assert.Equal(1, started);
    }

    [Fact(DisplayName = "交回写入契约段后按临时校验判定规则")]
    public void SubmittingEvaluatesRulesProvisionally()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = Live(
            Rules(
                Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, true)),
                new ExecutionRuleName("成稿"),
                new ExecutionExpression.Port(port, ExecutionTriggerState.Fired)));
        ExecutionRequestEntry requests = new(unit);

        ErrorOr<ExecutionStatus> fired = requests.SubmitOutputs([new ExecutionOutputValue(port, "结论")]);
        Assert.False(fired.IsError, fired.FirstError.Description);

        ErrorOr<ExecutionStatus> silent = requests.SubmitOutputs([new ExecutionOutputValue(port, "结论", Fires: false)]);
        silent.AssertErrorCode(ExecutionErrorCodes.RuleFailed);
    }

    [Fact(DisplayName = "状态读取带出规则已满足、未满足与待判定")]
    public void ReadStatusCarriesRuleEvaluations()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = Live(
            Rules(
                Request(new ExecutionOutputPort(port, ExecutionPortKind.Signal, true, true)),
                new ExecutionRuleName("成稿"),
                new ExecutionExpression.Port(port)));
        ExecutionRequestEntry requests = new(unit);

        ExecutionRuleEvaluation pending = Assert.Single(requests.ReadStatus().RuleEvaluations);
        Assert.Equal(ExecutionRuleOutcome.Pending, pending.Outcome);
        Assert.Equal([port], pending.MissingPorts);

        requests.SubmitOutputs([new ExecutionOutputValue(port, null, Fires: false)])
            .AssertErrorCode(ExecutionErrorCodes.RuleFailed);
        ExecutionRuleEvaluation violated = Assert.Single(requests.ReadStatus().RuleEvaluations);
        Assert.Equal(ExecutionRuleOutcome.Violated, violated.Outcome);
        Assert.Equal(ExecutionRulePortState.Unfired, Assert.Single(violated.Ports).State);

        Assert.False(requests.SubmitOutputs([new ExecutionOutputValue(port, null)]).IsError);
        ExecutionRuleEvaluation satisfied = Assert.Single(requests.ReadStatus().RuleEvaluations);
        Assert.Equal(ExecutionRuleOutcome.Satisfied, satisfied.Outcome);
        Assert.Equal(ExecutionRulePortState.Fired, Assert.Single(satisfied.Ports).State);
    }

    [Fact(DisplayName = "临时校验不成立时已合并的端口值保留，后续交回可覆盖修正")]
    public void ARejectedSubmissionKeepsTheMergedPortValue()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = Live(
            Rules(
                Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, true)),
                new ExecutionRuleName("成稿"),
                new ExecutionExpression.Port(port, ExecutionTriggerState.Fired)));
        ExecutionRequestEntry requests = new(unit);

        requests.SubmitOutputs([new ExecutionOutputValue(port, "旧结论", Fires: false)])
            .AssertErrorCode(ExecutionErrorCodes.RuleFailed);
        Assert.Equal("旧结论", unit.Snapshot().Contract.Outputs![port].Text);

        Assert.False(requests.SubmitOutputs([new ExecutionOutputValue(port, "新结论")]).IsError);
        Assert.True(unit.Snapshot().Contract.Outputs![port].Fires);
    }

    [Fact(DisplayName = "临时校验在端口未齐备时跳过规则")]
    public void ProvisionalValidationSkipsRulesWithMissingPorts()
    {
        ExecutionPortName complete = new("结论");
        ExecutionPortName pending = new("补充");
        NeutralExecution unit = Live(
            Rules(
                Request(
                    new ExecutionOutputPort(complete, ExecutionPortKind.Text, true, false),
                    new ExecutionOutputPort(pending, ExecutionPortKind.Text, true, false)),
                new ExecutionRuleName("齐全"),
                new ExecutionExpression.All(
                [
                    new ExecutionExpression.Port(complete, ExecutionTriggerState.Fired),
                    new ExecutionExpression.Port(pending, ExecutionTriggerState.Fired),
                ])));
        ExecutionRequestEntry requests = new(unit);

        ErrorOr<ExecutionStatus> submitted = requests.SubmitOutputs([new ExecutionOutputValue(complete, "结论")]);

        Assert.False(submitted.IsError, submitted.FirstError.Description);
        Assert.Contains(pending, submitted.Value.OutstandingOutputs);
    }

    [Fact(DisplayName = "未产出端口不被当作不触发，收口按输出不完整报错")]
    public void AMissingPortIsNotTreatedAsAnUnfiredPort()
    {
        ExecutionPortName produced = new("结论");
        ExecutionPortName missing = new("理由");
        NeutralExecution unit = Live(
            Rules(
                Request(
                    new ExecutionOutputPort(produced, ExecutionPortKind.Text, true, false)
                    {
                        Origin = ExecutionOutputOrigin.Executor,
                    },
                    new ExecutionOutputPort(missing, ExecutionPortKind.Text, true, true)),
                new ExecutionRuleName("未成稿"),
                new ExecutionExpression.Port(missing, ExecutionTriggerState.Unfired)));
        Assert.False(unit.RecordExecutorOutput(
            ExecutionOutput.FromPorts([new ExecutionOutputValue(produced, "结论")])).IsError);

        unit.SettleOutput();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains(snapshot.Failures, failure => failure.Code == ExecutionErrorCodes.OutputIncomplete
            && failure.Message.Contains(missing.Value, StringComparison.Ordinal));
        Assert.DoesNotContain(snapshot.Failures, failure => failure.Message.Contains("未成稿", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "上报无法完成时拒绝规则求值")]
    public void AReportBlocksRuleEvaluation()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = Live(
            Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)));
        ExecutionRequestEntry requests = new(unit);
        Assert.False(requests.ReportCannotComplete("缺少资料").IsError);

        requests.SubmitOutputs([new ExecutionOutputValue(port, "结论")]).AssertErrorCode(ExecutionCoreErrorCodes.ToolArgument);
    }

    [Fact(DisplayName = "收口时输出不完整返回输出不完整错误且不进入规则求值")]
    public void SettlingWithIncompleteOutputsReportsIncompleteWithoutEvaluatingRules()
    {
        ExecutionPortName first = new("结论");
        ExecutionPortName second = new("理由");
        NeutralExecution unit = Live(
            Rules(
                Request(
                    new ExecutionOutputPort(first, ExecutionPortKind.Text, true, false),
                    new ExecutionOutputPort(second, ExecutionPortKind.Text, true, false)),
                new ExecutionRuleName("都成稿"),
                new ExecutionExpression.Any(
                [
                    new ExecutionExpression.Port(first, ExecutionTriggerState.Fired),
                    new ExecutionExpression.Port(second, ExecutionTriggerState.Fired),
                ])));
        Assert.False(new ExecutionRequestEntry(unit)
            .SubmitOutputs([new ExecutionOutputValue(first, "结论")]).IsError);

        unit.SettleOutput();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains(snapshot.Failures, failure => failure.Code == ExecutionErrorCodes.OutputIncomplete
            && failure.Message.Contains(second.Value, StringComparison.Ordinal));
        Assert.DoesNotContain(snapshot.Failures, failure => failure.Message.Contains("都成稿", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "收口时规则不成立返回规则失败错误")]
    public void SettlingWithABrokenRuleReportsARuleFailure()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = Live(
            Rules(
                Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                }),
                new ExecutionRuleName("未成稿"),
                new ExecutionExpression.Port(port, ExecutionTriggerState.Unfired)));
        Assert.False(unit.RecordExecutorOutput(
            ExecutionOutput.FromPorts([new ExecutionOutputValue(port, "结论")])).IsError);

        unit.SettleOutput();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains(snapshot.Failures, failure => failure.Code == ExecutionErrorCodes.RuleFailed
            && failure.Message.Contains("未成稿", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "规则失败与输出不完整使用不同错误码")]
    public void RuleFailureAndIncompleteOutputUseDifferentCodes()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution broken = Live(
            Rules(
                Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                }),
                new ExecutionRuleName("未成稿"),
                new ExecutionExpression.Port(port, ExecutionTriggerState.Unfired)));
        Assert.False(broken.RecordExecutorOutput(
            ExecutionOutput.FromPorts([new ExecutionOutputValue(port, "结论")])).IsError);
        broken.SettleOutput();

        ErrorOr<Success> incomplete = ExecutionOutputRules.EnsureComplete(
            broken.Request,
            ExecutionOutputCache.Empty);

        incomplete.AssertErrorCode(ExecutionErrorCodes.OutputIncomplete);
        Assert.NotEqual(ExecutionErrorCodes.RuleFailed, incomplete.FirstError.Code);
    }

    [Fact(DisplayName = "全部执行输出端口齐备时收口成功并取装配结果")]
    public void SettlingWithCompleteOutputsSucceedsWithTheAssembledResult()
    {
        ExecutionPortName text = new("结论");
        ExecutionPortName signal = new("完成");
        NeutralExecution unit = Live(
            Request(
                new ExecutionOutputPort(text, ExecutionPortKind.Text, true, false)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                },
                new ExecutionOutputPort(signal, ExecutionPortKind.Signal, true, true)));
        Assert.False(unit.RecordExecutorOutput(ExecutionOutput.FromContent("结论产出")).IsError);
        Assert.False(new ExecutionRequestEntry(unit)
            .SubmitOutputs([new ExecutionOutputValue(signal, null)]).IsError);

        unit.SettleOutput();

        ExecutionSnapshot snapshot = unit.Snapshot();
        Assert.Equal(ExecutionState.Succeeded, snapshot.State);
        Assert.Equal(2, snapshot.Output?.Values.Count);
        Assert.Equal("结论产出", snapshot.Output?.Values.Single(value => value.Port == text).Text);
    }

    [Fact(DisplayName = "临时校验在端口齐备时判定失败")]
    public void ProvisionalValidationJudgesACompleteRule()
    {
        ExecutionPortName port = new("结论");
        NeutralExecution unit = Live(
            Rules(
                Request(new ExecutionOutputPort(port, ExecutionPortKind.Text, true, false)),
                new ExecutionRuleName("成稿"),
                new ExecutionExpression.Port(port, ExecutionTriggerState.Unfired)));
        ExecutionRequestEntry requests = new(unit);

        ErrorOr<ExecutionStatus> submitted = requests.SubmitOutputs([new ExecutionOutputValue(port, "结论")]);

        submitted.AssertErrorCode(ExecutionErrorCodes.RuleFailed);
    }

    [Fact(DisplayName = "ContinueFrom 只复制契约段，不复制执行器段")]
    public void ContinueFromCopiesTheContractSectionOnly()
    {
        ExecutionPortName contract = new("结论");
        ExecutionPortName executor = new("固定");
        NeutralExecution source = new(
            new ExecutionId(1),
            Request(
                new ExecutionOutputPort(contract, ExecutionPortKind.Text, true, false),
                new ExecutionOutputPort(executor, ExecutionPortKind.Text, false, false)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                }),
            TestTime.Clock());
        source.MarkRunning();
        Assert.False(source.RecordExecutorOutput(
            ExecutionOutput.FromPorts([new ExecutionOutputValue(executor, "执行器产出")])).IsError);
        Assert.False(new ExecutionRequestEntry(source)
            .SubmitOutputs([new ExecutionOutputValue(contract, "契约产出")]).IsError);

        NeutralExecution target = new(new ExecutionId(2), source.Request, TestTime.Clock());
        target.ContinueFrom(source);

        ExecutionSnapshot inherited = target.Snapshot();
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue>? outputs = inherited.Contract.Outputs;
        Assert.NotNull(outputs);
        Assert.Equal(new ExecutionId(1), inherited.ContinuedFrom);
        Assert.Equal("契约产出", outputs[contract].Text);
        Assert.DoesNotContain(executor, outputs.Keys);
        Assert.False(target.Outputs.Outputs.ExecutorOutputs.ContainsKey(executor));
    }

    private static NeutralExecution Live(ExecutionRequest request)
    {
        NeutralExecution unit = new(new ExecutionId(1), request, TestTime.Clock());
        unit.MarkRunning();

        return unit;
    }

    private static ExecutionRequest Rules(
        ExecutionRequest request,
        ExecutionRuleName name,
        ExecutionExpression expression) =>
        request with
        {
            Rules = new ExecutionRuleTable([new ExecutionRule(name, expression)]),
        };

    private sealed class UnusedFactory : IExecutionRunnerFactory
    {
        public IExecutionRunner Create(
            IExecutionParameters parameters,
            IExecutionRequestEntry requests) =>
            throw new InvalidOperationException("目标不一致时不应建立运行器。");
    }

    private sealed class TestRecordWriter : IProcessRecordWriter
    {
        private readonly List<ProcessRecordEntry> _entries = [];

        public IReadOnlyList<ProcessRecordEntry> Entries => _entries;

        public event ProgressTextHandler? ProgressReported;

        public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
            Entry(new ProcessRecordEntry(DateTimeOffset.UnixEpoch, level, label, text));

        public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
            _entries.Add(new ProcessRecordEntry(DateTimeOffset.UnixEpoch, level, label, text));

        public void AppendContent(string format, string label, string delta)
        {
            if (_entries.Count > 0 && _entries[^1].Format == format && _entries[^1].Label == label)
            {
                _entries[^1] = _entries[^1] with { Text = _entries[^1].Text + delta };
                return;
            }

            _entries.Add(new ProcessRecordEntry(DateTimeOffset.UnixEpoch, ProcessRecordLevel.Information, format, label, delta));
        }

        public void ReportProgress(string text) => Progress(text);

        public void Entry(ProcessRecordEntry entry) => _entries.Add(entry);

        public void Progress(string text) => ProgressReported?.Invoke(text);
    }

    private sealed class TestDataSource(ExecutorIdentity? executor = null) : IExecutionDataSource
    {
        public ExecutorIdentity Executor { get; } = executor ?? new("test.executor");

        public ExecutionData Data { get; private set; } = ExecutionData.Initial;

        public event Action? DataChanged;

        public void Publish(ExecutionData data)
        {
            Data = data;
            DataChanged?.Invoke();
        }
    }
}