using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.Execution;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.TaskModel.Runtime;
using Kuroe.Kernel.TaskModel.Runtime.Persistence;
using Kuroe.Maf.Record.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Flow.TestSupport;
using Kuroe.TestSupport;

namespace Kuroe.Maf.Control.Tests;

/// <summary>MAF 流程控制：MAF 运行期推进步骤，每次步骤运行产生一次 Kuroe 执行。</summary>
public sealed class MafFlowControlTests
{
    private static readonly string[] ForkedSteps = ["起点", "左", "右"];

    [Fact(DisplayName = "控制运行每个步骤并完成任务")]
    public async Task ControlRunsEveryStepAndCompletesTheTask()
    {
        Harness harness = new();
        harness.Start();

        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Equal(2, harness.Work.Executions.Count);
        Assert.All(harness.Work.Executions, execution => Assert.Equal(ExecutionState.Succeeded, execution.State));
        Assert.Equal(["第一步", "第二步"], harness.Work.Executions.Select(execution => execution.Request.Step.Value));
    }

    [Fact(DisplayName = "步骤模型取步骤输入")]
    public async Task StepModelComesFromTheStepInput()
    {
        List<string> models = [];
        MafStep step = new(
            new MafNodeId("唯一"),
            "唯一",
            [new PortName("输出")],
            new RecordingInvocationFactory(models),
            new ModelPlans())
        {
            ModelPort = MafFlowDefinition.ModelPort,
            NeedsFlowModel = false,
            OutputPlan = [new MafOutputPort(new PortName("输出"), ExecutionPortKind.Text, Required: false)],
        };
        MafFlowDefinition definition = new(
            new FlowName("模型"),
            [new MafStartPort(MafFlowDefinition.ModelPort)],
            [step],
            []);
        Harness harness = new(
            definition: definition,
            inputs: new StartInputs([new StartInput(MafFlowDefinition.ModelPort, "flow-model")]));

        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Equal(2, models.Count);
        Assert.Equal("step-model", models[^1]);
    }

    [Fact(DisplayName = "控制为存档留下检查点")]
    public async Task ControlLeavesACheckpointForTheArchive()
    {
        Harness harness = new();
        harness.Start();

        await harness.WaitUntilAsync(() => harness.Work.Completed);

        FlowRecord record = harness.Work.UnderLock(() => new MafFlowRecordSource().CaptureRecord(harness.Work));
        MafFlowStateRecord state = Assert.IsType<MafFlowStateRecord>(record.State);

        Assert.False(string.IsNullOrEmpty(state.CheckpointId));
        Assert.False(string.IsNullOrEmpty(state.CheckpointData));
        Assert.Empty(state.PendingSteps);
    }

    [Fact(DisplayName = "视图列出定义步骤与开始端口")]
    public void ViewListsDefinitionStepsAndStartPorts()
    {
        Harness harness = new();

        TaskSnapshot snapshot = harness.Work.Snapshot();

        Assert.Equal("测试", snapshot.View.Name);
        Assert.Equal(["第一步", "第二步"], snapshot.View.Steps.Select(step => step.Label));
        Assert.Equal(["目标", "MODEL_NAME"], snapshot.View.StartPorts.Select(port => port.Name));
        Assert.All(snapshot.View.StartPorts, port => Assert.Equal("Text", port.Kind));
        Assert.Equal(["输出"], snapshot.View.Steps[0].Outputs.Select(port => port.Name));
    }

    [Fact(DisplayName = "运行视图带实现标识与步骤")]
    public void ViewCarriesImplementationPageAndSections()
    {
        Harness harness = new();

        TaskSnapshot snapshot = harness.Work.Snapshot();

        Assert.Equal("maf", snapshot.View.Implementation.Value);
        Assert.NotEmpty(snapshot.View.Steps);
    }

    [Fact(DisplayName = "运行视图的步骤执行器身份取自执行装配")]
    public void ViewStepExecutorComesFromTheInvocationFactory()
    {
        Harness harness = new();

        TaskSnapshot snapshot = harness.Work.Snapshot();

        Assert.All(snapshot.View.Steps, step => Assert.Equal(TestFlow.Executor, step.Executor));
    }

    [Fact(DisplayName = "执行视图的输出端口来自执行产出")]
    public async Task ExecutionOutputsComeFromTheExecutionOutput()
    {
        FakeRunnerFactory runners = new(() => new FakeRunner
        {
            PortOutputs = [new ExecutionOutputValue(new ExecutionPortName("输出"), "步骤产出")],
        });
        Harness harness = new(runners, TestFlow.SingleStep(runners));
        harness.Start();

        await harness.WaitUntilAsync(() => harness.Work.Executions.Count > 0
            && harness.Work.Executions.All(execution => !execution.IsLive));

        FlowExecutionView execution = Assert.Single(
            Assert.Single(harness.Work.Snapshot().View.Steps).Executions);
        FlowPortView output = Assert.Single(execution.Outputs);
        Assert.Equal(("输出", "步骤产出"), (output.Name, output.Text));
    }

    [Fact(DisplayName = "步骤中断暂停任务恢复后继续")]
    public async Task InterruptedStepPausesTheTaskAndResumeContinues()
    {
        int created = 0;
        FakeRunnerFactory runners = new(() => new FakeRunner
        {
            Block = Interlocked.Increment(ref created) == 1,
        });
        Harness harness = new(runners, TestFlow.SingleStep(runners));
        harness.Start();

        await WaitForRunner(runners, 1);
        ExecutionId execution = Assert.Single(harness.Work.Executions).Id;
        Assert.False(harness.Stop(execution).IsError);

        await harness.WaitUntilAsync(() => harness.Work.Lifecycle == TaskLifecycle.Paused);
        Assert.Equal(TaskState.Paused, harness.Work.State);

        harness.Resume();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Contains(harness.Work.Executions, candidate => candidate.State == ExecutionState.Interrupted);
        Assert.Contains(harness.Work.Executions, candidate => candidate.State == ExecutionState.Succeeded);
    }

    [Fact(DisplayName = "关闭等待循环停止")]
    public async Task ShutdownWaitsForTheLoopToStop()
    {
        FakeRunnerFactory runners = new(() => new FakeRunner { Block = true });
        Harness harness = new(runners, TestFlow.SingleStep(runners));
        harness.Start();
        await WaitForRunner(runners, 1);

        await harness.Flow.ShutdownAsync();

        Assert.Equal(0, harness.Flow.ActiveControls);
        Assert.Equal(TaskLifecycle.Active, harness.Work.Lifecycle);
        Assert.All(harness.Work.Executions,
            execution => Assert.Equal(ExecutionState.Interrupted, execution.State));
    }

    [Fact(DisplayName = "视图把失败步骤标记为阻塞")]
    public async Task ViewMarksAFailedStepAsBlocked()
    {
        FakeRunnerFactory runners = new(() => new FakeRunner
        {
            Failure = Error.Failure("Test.Failure", "失败"),
        });
        Harness harness = new(runners, TestFlow.SingleStep(runners));
        harness.Start();

        await harness.WaitUntilAsync(() => harness.Work.State == TaskState.Blocked);
        FlowStepView step = Assert.Single(harness.Work.Snapshot().View.Steps);

        Assert.Equal(FlowItemState.Blocked, step.State);
        Assert.Equal("失败", step.Block);
    }

    [Fact(DisplayName = "上报无法完成的步骤停在阻塞且不标记完成")]
    public async Task ACannotCompleteStepSettlesBlocked()
    {
        FakeRunnerFactory runners = new(() => new FakeRunner { CannotCompleteReason = "缺少资料" });
        Harness harness = new(runners, TestFlow.SingleStep(runners));
        harness.Start();

        await harness.WaitUntilAsync(() => harness.Work.State == TaskState.Blocked);

        var execution = Assert.Single(harness.Work.Executions);
        Assert.Equal(ExecutionState.Failed, execution.State);
        Assert.Null(execution.Output);
        Assert.False(harness.Work.Completed);
        FlowStepView step = Assert.Single(harness.Work.Snapshot().View.Steps);
        Assert.Equal(FlowItemState.Blocked, step.State);
        Assert.Equal("模型报告无法完成：缺少资料", step.Block);
    }

    [Fact(DisplayName = "恢复重建状态执行与检查点")]
    public async Task RestoreRebuildsStateExecutionsAndCheckpoint()
    {
        Harness harness = new();
        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        ErrorOr<TaskRecord> captured = new TaskRecordCapture(harness.Work).CaptureRecord();
        Assert.False(captured.IsError);

        MafFlowSubmission submission = new(new MafFlowCatalog([TestFlow.Definition()]), harness.Gateway);
        ErrorOr<FlowRestore> restored = submission.Restore(captured.Value);

        Assert.False(restored.IsError);
        Assert.Equal(2, restored.Value.Executions.Count);
        Assert.Equal(2, restored.Value.StartTexts.Texts.Count);
        MafFlowStateRecord state = Assert.IsType<MafFlowStateRecord>(captured.Value.Flow.State);
        Assert.Equal("test-model", state.Model);
        Assert.False(string.IsNullOrEmpty(state.CheckpointId));
    }

    [Fact(DisplayName = "模板暴露开始端口与步骤")]
    public void TemplatesExposeStartPortsAndSteps()
    {
        MafFlowTemplates templates = new(new MafFlowCatalog([TestFlow.Definition()]));
        FlowTemplateView template = Assert.Single(templates.All());

        Assert.Equal("测试", template.Name);
        Assert.Equal(["目标", "MODEL_NAME"], template.StartPorts.Select(port => port.Name));
        Assert.All(template.StartPorts, port => Assert.Equal("Text", port.Kind));
        Assert.Equal(["第一步", "第二步"], template.Steps.Select(step => step.Label));
    }

    [Fact(DisplayName = "控制运行分叉步骤")]
    public async Task ControlRunsForkedSteps()
    {
        Harness harness = new(definition: TestFlow.Fork());
        harness.Start();

        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Equal(
            ForkedSteps.Order(StringComparer.Ordinal),
            harness.Work.Executions.Select(execution => execution.Request.Step.Value).Order(StringComparer.Ordinal));
        Assert.All(harness.Work.Executions, execution => Assert.Equal(ExecutionState.Succeeded, execution.State));
    }

    [Fact(DisplayName = "终止保留未完成步骤")]
    public async Task TerminateKeepsUnfinishedSteps()
    {
        FakeRunnerFactory runners = new(() => new FakeRunner { Block = true });
        Harness harness = new(runners, TestFlow.Definition(runners));
        harness.Start();
        await WaitForRunner(runners, 1);
        await harness.WaitUntilAsync(() => harness.Pending().SequenceEqual(["第二步"]));

        Assert.False(harness.Terminate().IsError);
        await harness.WaitUntilAsync(() => harness.Work.Executions.All(execution => !execution.IsLive));

        Assert.Equal(TaskLifecycle.Terminated, harness.Work.Lifecycle);
        Assert.Equal(["第二步"], harness.Pending());
        Assert.DoesNotContain(
            harness.Work.RecordEntries,
            entry => entry.Text.Contains("可恢复阻塞", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "暂停保留检查点且恢复不重复执行已完成步骤")]
    public async Task PauseKeepsTheTaskPausedAndResumeContinuesFromTheCheckpoint()
    {
        int created = 0;
        FakeRunnerFactory runners = new(() => new FakeRunner
        {
            Block = Interlocked.Increment(ref created) == 2,
        });
        Harness harness = new(runners, TestFlow.Definition(runners));
        harness.Start();
        await WaitForRunner(runners, 2);
        await harness.WaitUntilAsync(() => harness.Work.RecordEntries.Any(entry =>
            entry.Text.Contains("MAF 步骤 第二步 开始", StringComparison.Ordinal)));

        Assert.False(harness.Pause().IsError);
        await harness.WaitUntilAsync(() => harness.Work.State == TaskState.Paused);
        await harness.WaitUntilAsync(() => harness.Pending().Length == 1);

        harness.Resume();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Single(harness.Work.Executions, execution => execution.Request.Step.Value == "第一步");
        Assert.Equal(2, harness.Work.Executions.Count(execution => execution.Request.Step.Value == "第二步"));
        Assert.Contains(harness.Work.Executions, execution => execution.State == ExecutionState.Interrupted);
        Assert.Contains(harness.Work.Executions, execution => execution.State == ExecutionState.Succeeded);
        Assert.DoesNotContain(
            harness.Work.RecordEntries,
            entry => entry.Text.Contains("可恢复阻塞", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "暂停按执行记录校正待执行步骤，不依赖尚未消费的开始事件")]
    public async Task PauseReconcilesPendingStepsFromExecutionsWhenEventsLag()
    {
        int created = 0;
        FakeRunnerFactory runners = new(() => new FakeRunner
        {
            Block = Interlocked.Increment(ref created) == 2,
        });
        Harness harness = new(runners, TestFlow.Definition(runners));
        harness.Start();
        await WaitForRunner(runners, 2);
        await harness.WaitUntilAsync(() => harness.Work.Executions.Count == 2
            && harness.Work.Executions[0].State == ExecutionState.Succeeded
            && harness.Work.Executions[1].IsLive);

        // 开始与完成事件尚未被消费时，步骤仍全部留在待执行步骤里。
        harness.Work.UnderLock(() =>
        {
            MafFlowState state = MafFlowAccess.State(harness.Work);
            state.PendingSteps.Clear();
            state.PendingSteps.AddRange([new MafNodeId("第一步"), new MafNodeId("第二步")]);
            return true;
        });

        Assert.False(harness.Pause().IsError);

        Assert.Equal(["第二步"], harness.Pending());
    }

    [Fact(DisplayName = "暂停后立即恢复仍从检查点继续")]
    public async Task PauseThenImmediateResumeContinuesFromTheCheckpoint()
    {
        int created = 0;
        FakeRunnerFactory runners = new(() => new FakeRunner
        {
            Block = Interlocked.Increment(ref created) == 2,
        });
        Harness harness = new(runners, TestFlow.Definition(runners));
        harness.Start();
        await WaitForRunner(runners, 2);

        Assert.False(harness.Pause().IsError);
        harness.Resume();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Single(harness.Work.Executions, execution => execution.Request.Step.Value == "第一步");
        Assert.Equal(2, harness.Work.Executions.Count(execution => execution.Request.Step.Value == "第二步"));
        Assert.Contains(harness.Work.Executions, execution => execution.State == ExecutionState.Interrupted);
        Assert.Contains(harness.Work.Executions, execution => execution.State == ExecutionState.Succeeded);
    }

    [Fact(DisplayName = "恢复步骤沿用来源执行的恢复载荷")]
    public async Task ResumedStepContinuesFromTheInterruptedExecution()
    {
        int created = 0;
        FakeRunnerFactory runners = new(() =>
        {
            int index = Interlocked.Increment(ref created);
            FakeRunner runner = new() { Block = index == 2 };
            if (index == 2)
            {
                runner.Payloads.Add(new Kuroe.Kernel.Execution.Contract.Data.ExecutionPayload("test", "state"));
            }

            return runner;
        });
        Harness harness = new(runners, TestFlow.Definition(runners));
        harness.Start();
        await WaitForRunner(runners, 2);
        await harness.WaitUntilAsync(() => harness.Work.RecordEntries.Any(entry =>
            entry.Text.Contains("MAF 步骤 第二步 开始", StringComparison.Ordinal)));

        Assert.False(harness.Pause().IsError);
        await harness.WaitUntilAsync(() => harness.Work.State == TaskState.Paused);

        harness.Resume();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        IExecution[] second = [.. harness.Work.Executions.Where(execution => execution.Request.Step.Value == "第二步")];
        Assert.Equal(2, second.Length);
        Assert.Equal(ExecutionState.Interrupted, second[0].State);
        Assert.Equal(ExecutionState.Succeeded, second[1].State);
        Assert.Equal(second[0].Id, second[1].Snapshot().ContinuedFrom);
        Assert.Equal(new Kuroe.Kernel.Execution.Contract.Data.ExecutionPayload("test", "state"), runners.Runners[2].Seed);
    }

    [Fact(DisplayName = "内容产出映射为文本端口并放行信号端口")]
    public async Task ContentOutputMapsTextAndSignalPorts()
    {
        PortName output = new("输出");
        PortName completed = new("完成");
        List<IReadOnlyList<MafStepOutput>> received = [];
        FakeRunnerFactory runners = new(() => new FakeRunner { Content = "命令输出" });
        MafStep command = new(
            new MafNodeId("命令"),
            "命令",
            [output, completed],
            TestFlow.Invocation(runners),
            new EmptyPlans())
        {
            OutputPlan =
            [
                new MafOutputPort(output, ExecutionPortKind.Text)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                },
                new MafOutputPort(completed, ExecutionPortKind.Signal)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                },
            ],
        };
        MafStep downstream = new(
            new MafNodeId("下游"),
            "下游",
            [],
            TestFlow.Invocation(runners),
            new RecordingPlans(received));
        MafFlowDefinition definition = TestFlow.Definition(
            [command, downstream],
            [TestFlow.Edge("命令", "下游")]);
        Harness harness = new(runners, definition);

        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        IReadOnlyList<MafStepOutput> outputs = Assert.Single(received);
        Assert.Contains(outputs, value => value.Port == output && value.Text == "命令输出");
        Assert.Contains(outputs, value => value.Port == completed && value.Text.Length == 0);
    }

    [Fact(DisplayName = "执行器端口按运行器产出交回")]
    public async Task ExecutorPortsAreProducedByTheRunner()
    {
        PortName output = new("输出");
        MafStep step = new(
            new MafNodeId("执行器产出"),
            "执行器产出",
            [output],
            TestFlow.Invocation(TestFlow.Factory),
            new EmptyPlans())
        {
            OutputPlan =
            [
                new MafOutputPort(output, ExecutionPortKind.Text)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                },
            ],
        };
        MafFlowDefinition definition = new(
            new FlowName("投影"),
            [],
            [step],
            []);
        Harness harness = new(definition: definition, inputs: new StartInputs([]));

        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.True(harness.Work.Completed);
        Assert.Equal(
            ExecutionState.Succeeded,
            Assert.Single(harness.Work.Executions).State);
    }

    [Fact(DisplayName = "执行参数保留输入与输出端口说明")]
    public async Task ExecutionParametersKeepPortDescriptions()
    {
        PortName input = new("输入");
        PortName output = new("输出");
        ExecutionParameterContext? captured = null;
        MafStep step = new(
            new MafNodeId("唯一"),
            "唯一",
            [output],
            new CapturingInvocationFactory(context => captured = context),
            new EmptyPlans())
        {
            InputPorts =
            [
                new MafInputPort(
                    input,
                    ExecutionPortKind.Text,
                    true,
                    false,
                    false,
                    null,
                    null,
                    "输入说明"),
            ],
            OutputPlan = [new MafOutputPort(output, ExecutionPortKind.Text, Required: false) { Description = "输出说明" }],
        };
        MafFlowDefinition definition = TestFlow.Definition([step], []);
        Harness harness = new(definition: definition);

        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.NotNull(captured);
        Assert.Equal("输入说明", Assert.Single(captured.InputPorts).Description);
        Assert.Equal("输出说明", Assert.Single(captured.OutputPorts).Description);
        Assert.Equal(
            "输出说明",
            Assert.Single(Assert.Single(harness.Work.Executions).Request.OutputPorts).Description);
    }

    [Fact(DisplayName = "执行请求与执行参数排除固定常量端口")]
    public async Task ExecutionRequestAndParametersExcludeFixedConstantPorts()
    {
        PortName dynamic = new("输出");
        PortName constant = new("固定");
        ExecutionParameterContext? captured = null;
        List<string> requestPorts = [];
        MafStep step = new(
            new MafNodeId("唯一"),
            "唯一",
            [dynamic, constant],
            new CapturingInvocationFactory(context => captured = context),
            new EmptyPlans())
        {
            OutputPlan =
            [
                new MafOutputPort(dynamic, ExecutionPortKind.Text),
                new MafOutputPort(constant, ExecutionPortKind.Text) { Constant = true, Value = "固定值" },
            ],
        };
        MafFlowDefinition definition = TestFlow.Definition([step], []);
        Harness harness = new(definition: definition);
        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        requestPorts.AddRange(
            Assert.Single(harness.Work.Executions).Request.OutputPorts.Select(port => port.Name.Value));

        Assert.Equal([dynamic.Value], requestPorts);
        Assert.NotNull(captured);
        Assert.Equal([dynamic.Value], captured.OutputPorts.Select(port => port.Name.Value));
    }

    [Fact(DisplayName = "步骤携带的规则进入运行请求")]
    public async Task StepRulesReachTheRunningRequest()
    {
        ExecutionRuleTable rules = Rules();
        MafStep step = TestFlow.Step("唯一", TestFlow.Factory) with { Rules = rules };
        Harness harness = new(definition: TestFlow.Definition([step], []));

        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Same(rules, Assert.Single(harness.Work.Executions).Request.Rules);
    }

    [Fact(DisplayName = "恢复请求携带同一份规则")]
    public async Task RestoreRequestsCarryTheSameRules()
    {
        ExecutionRuleTable rules = Rules();
        MafStep step = TestFlow.Step("唯一", TestFlow.Factory) with { Rules = rules };
        MafFlowDefinition definition = TestFlow.Definition([step], []);
        Harness harness = new(definition: definition);
        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        ErrorOr<TaskRecord> captured = new TaskRecordCapture(harness.Work).CaptureRecord();
        Assert.False(captured.IsError);

        MafFlowSubmission submission = new(new MafFlowCatalog([definition]), harness.Gateway);
        ErrorOr<FlowRestore> restored = submission.Restore(captured.Value);

        Assert.False(restored.IsError);
        IExecution execution = Assert.Single(restored.Value.Executions);
        Assert.Same(rules, execution.Request.Rules);
    }

    [Fact(DisplayName = "端口映射保留说明")]
    public void PortMappingKeepsDescriptions()
    {
        MafOutputPort output = new(new PortName("输出"), ExecutionPortKind.Text)
        {
            Description = "输出说明",
        };
        MafInputPort input = new(
            new PortName("输入"),
            ExecutionPortKind.Text,
            true,
            false,
            false,
            null,
            null,
            "输入说明");

        Assert.Equal("输出说明", MafExecutionPorts.Output(output).Description);
        Assert.Equal("输入说明", MafExecutionPorts.Input(input).Description);
    }

    private static ExecutionRuleTable Rules() =>
        ExecutionRuleTable.Create(
        [
            new ExecutionRule(
                new ExecutionRuleName("成稿"),
                new ExecutionExpression.Port(new ExecutionPortName("输出")),
                "输出必须交回"),
        ]).Value;

    private static async Task<FakeRunner> WaitForRunner(FakeRunnerFactory runners, int index)
    {
        ChangeWaiter waiter = new();
        void OnCreated(FakeRunner runner) => waiter.Raise();

        runners.Created += OnCreated;
        try
        {
            await waiter.UntilAsync(() => runners.Runners.Count >= index);
        }
        finally
        {
            runners.Created -= OnCreated;
        }

        FakeRunner created = runners.Runners[index - 1];
        await created.Started.Task.WaitAsync(TestTimeouts.HangGuard);

        return created;
    }

    private sealed class EmptyPlans : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context) => [];
    }

    private sealed class RecordingPlans(List<IReadOnlyList<MafStepOutput>> received) : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context)
        {
            received.Add([.. context.Upstream]);
            return [];
        }
    }

    private sealed class CapturingInvocationFactory(Action<ExecutionParameterContext> capture) : IMafStepInvocationFactory
    {
        public ExecutorIdentity Executor => TestFlow.Executor;

        public ErrorOr<ExecutionInvocation> Create(
            MafNodeId nodeId,
            string model,
            ExecutionParameterContext context)
        {
            capture(context);

            return new ExecutionInvocation(
                nodeId.ToExecutionStepId(),
                Executor,
                TestFlow.Factory,
                EmptyExecutionParameters.Instance);
        }
    }

    private sealed class RecordingInvocationFactory(List<string> models) : IMafStepInvocationFactory
    {
        public ExecutorIdentity Executor => TestFlow.Executor;

        public ErrorOr<ExecutionInvocation> Create(
            MafNodeId nodeId,
            string model,
            ExecutionParameterContext context)
        {
            models.Add(model);

            return new ExecutionInvocation(
                nodeId.ToExecutionStepId(),
                Executor,
                TestFlow.Factory,
                EmptyExecutionParameters.Instance);
        }
    }

    private sealed class ModelPlans : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context) =>
        [
            new MafStepInput(
                MafFlowDefinition.ModelPort,
                ExecutionPortKind.Text,
                Required: false,
                DefaultText: null,
                Source: null,
                SourceKey: null,
                "step-model",
                UpstreamNode: null),
        ];
    }

    private sealed class Harness
    {
        internal Harness(FakeRunnerFactory? runners = null, MafFlowDefinition? definition = null, StartInputs? inputs = null)
        {
            FakeRunnerFactory factory = runners ?? new FakeRunnerFactory(() => new FakeRunner());
            MafFlowDefinition flow = definition ?? TestFlow.Definition(factory);
            MafFlowCatalog flows = new([flow]);
            ExecutionIndex index = new();
            IExecutionRuntime executions = new ExecutionRuntime(
                new ExecutionDispatcher(),
                TestTime.Clock());
            Registry = new TaskRegistry(index, pauseOnRestore: false);
            Gateway = new TaskExecutionGateway(index, executions);
            Flow = new FlowRuntime(executions);
            FlowProvider provider = new(
                new MafFlowIdentity(flows),
                new MafFlowSubmission(flows, Gateway),
                null,
                new MafFlowControlFactory(Gateway, new GuidCheckpointIdSource()),
                new MafFlowPresentation(),
                new MafFlowRecordSource());

            FlowSubmission submission = new MafFlowSubmission(flows, Gateway)
                .Prepare(new TaskId(1), flow.Name, inputs ?? TestFlow.Inputs(), "标题")
                .Value;
            Work = new WorkTask(
                Registry,
                executions,
                new TaskId(1),
                submission.State.Inputs,
                submission.StartTexts,
                submission.Title,
                provider,
                submission.State,
                submission.Definition,
                time: TestTime.Clock());
            Registry.Adopt(Work);
        }

        internal TaskRegistry Registry { get; }

        internal TaskExecutionGateway Gateway { get; }

        internal FlowRuntime Flow { get; }

        internal WorkTask Work { get; }

        /// <summary>等任务状态满足条件，靠任务域的变更通知唤醒。</summary>
        internal async Task WaitUntilAsync(Func<bool> condition)
        {
            ChangeWaiter waiter = new();
            void OnChanged(TaskId _) => waiter.Raise();

            Registry.Changed += OnChanged;
            try
            {
                await waiter.UntilAsync(condition);
            }
            finally
            {
                Registry.Changed -= OnChanged;
            }
        }

        internal void Start() =>
            Work.UnderLock(() =>
            {
                Flow.Start(Work);
                return true;
            });

        internal ErrorOr<Success> Stop(ExecutionId id) =>
            Work.UnderLock(() => Flow.StopExecution(Work, id));

        internal ErrorOr<Success> Pause() =>
            Work.UnderLock(() =>
            {
                ErrorOr<Success> paused = ((ITaskFlowContext)Work).Pause();
                if (!paused.IsError)
                {
                    Flow.Pause(Work);
                }

                return paused;
            });

        internal ErrorOr<Success> Terminate() => Work.UnderLock(() => Flow.Terminate(Work));

        internal string[] Pending() =>
            Work.UnderLock(() =>
                ((MafFlowStateRecord)new MafFlowRecordSource().CaptureRecord(Work).State).PendingSteps.ToArray());

        internal void Resume() =>
            Work.UnderLock(() =>
            {
                ((ITaskFlowContext)Work).ResumeTask();
                Flow.ResumeTask(Work);
                return true;
            });


    }
}