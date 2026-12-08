using ErrorOr;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.Execution;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.Tasks.Runtime;
using Kuroe.Kernel.Tasks.Runtime.Persistence;
using Kuroe.Maf.Records.Shared;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Records.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Flow.TestSupport;

namespace Kuroe.Maf.Control.Tests;

/// <summary>MAF 流程控制：MAF 运行期推进步骤，每次步骤运行产生一次 Kuroe 执行。</summary>
public sealed class MafFlowControlTests
{
    private static readonly string[] ForkedSteps = ["起点", "左", "右"];

    [Fact(DisplayName = "控制运行每个步骤并完成任务")]
    public async Task Control_runs_every_step_and_completes_the_task()
    {
        Harness harness = new();
        harness.Start();

        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Equal(2, harness.Work.Executions.Count);
        Assert.All(harness.Work.Executions, execution => Assert.Equal(ExecutionState.Succeeded, execution.State));
        Assert.Equal(["第一步", "第二步"], harness.Work.Executions.Select(execution => execution.Request.Step.Value));
    }

    [Fact(DisplayName = "步骤模型取步骤输入")]
    public async Task Step_model_comes_from_the_step_input()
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
    public async Task Control_leaves_a_checkpoint_for_the_archive()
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
    public void View_lists_definition_steps_and_start_ports()
    {
        Harness harness = new();

        TaskSnapshot snapshot = harness.Work.Snapshot();

        Assert.Equal("测试", snapshot.View.Name);
        Assert.Equal(["第一步", "第二步"], snapshot.View.Steps.Select(step => step.Label));
        Assert.Equal(["目标", "MODEL_NAME"], snapshot.View.StartPorts.Select(port => port.Name));
        Assert.All(snapshot.View.StartPorts, port => Assert.Equal("Text", port.Kind));
        Assert.Equal(["输出"], snapshot.View.Steps[0].Outputs.Select(port => port.Name));
    }

    [Fact(DisplayName = "运行视图带实现标识、块页面形态与表现段")]
    public void View_carries_implementation_page_and_sections()
    {
        Harness harness = new();

        TaskSnapshot snapshot = harness.Work.Snapshot();

        Assert.Equal("maf", snapshot.View.Implementation.Value);
        Assert.Equal(FlowPageShapes.Block, snapshot.View.Page);
        Assert.Contains(snapshot.View.Sections, section => section.Title == "步骤");
        Assert.Contains(snapshot.View.Sections, section => section.Title == "检查点");
    }

    [Fact(DisplayName = "运行视图的步骤执行器身份取自执行装配")]
    public void View_step_executor_comes_from_the_invocation_factory()
    {
        Harness harness = new();

        TaskSnapshot snapshot = harness.Work.Snapshot();

        Assert.All(snapshot.View.Steps, step => Assert.Equal(TestFlow.Executor, step.Executor));
    }

    [Fact(DisplayName = "执行视图的输出端口来自执行产出")]
    public async Task Execution_outputs_come_from_the_execution_output()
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
    public async Task Interrupted_step_pauses_the_task_and_resume_continues()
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
    public async Task Shutdown_waits_for_the_loop_to_stop()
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

    [Fact(DisplayName = "重跑从入口重启失败流程")]
    public async Task Rerun_restarts_a_failed_flow_from_the_entry()
    {
        int created = 0;
        FakeRunnerFactory runners = new(() => new FakeRunner
        {
            Failure = Interlocked.Increment(ref created) == 1
                ? Error.Failure("Test.Failure", "第一步失败")
                : null,
        });
        Harness harness = new(runners, TestFlow.SingleStep(runners));
        harness.Start();

        await harness.WaitUntilAsync(() => harness.Work.State == TaskState.Blocked);
        Assert.Equal(1, harness.Rerun());
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Contains(harness.Work.Executions, execution => execution.State == ExecutionState.Failed);
        Assert.Contains(harness.Work.Executions, execution => execution.State == ExecutionState.Succeeded);
    }

    [Fact(DisplayName = "视图把失败步骤标记为阻塞")]
    public async Task View_marks_a_failed_step_as_blocked()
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
    public async Task A_cannot_complete_step_settles_blocked()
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
    public async Task Restore_rebuilds_state_executions_and_checkpoint()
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
    public void Templates_expose_start_ports_and_steps()
    {
        MafFlowTemplates templates = new(new MafFlowCatalog([TestFlow.Definition()]));
        FlowTemplateView template = Assert.Single(templates.All());

        Assert.Equal("测试", template.Name);
        Assert.Equal(["目标", "MODEL_NAME"], template.StartPorts.Select(port => port.Name));
        Assert.All(template.StartPorts, port => Assert.Equal("Text", port.Kind));
        Assert.Equal(["第一步", "第二步"], template.Steps.Select(step => step.Label));
    }

    [Fact(DisplayName = "控制运行分叉步骤")]
    public async Task Control_runs_forked_steps()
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
    public async Task Terminate_keeps_unfinished_steps()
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
            harness.Work.JournalEntries,
            entry => entry.Text.Contains("可恢复阻塞", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "暂停保持任务暂停并从入口恢复")]
    public async Task Pause_keeps_the_task_paused_and_resumes_from_entry()
    {
        int created = 0;
        FakeRunnerFactory runners = new(() => new FakeRunner
        {
            Block = Interlocked.Increment(ref created) == 1,
        });
        Harness harness = new(runners, TestFlow.Definition(runners));
        harness.Start();
        await WaitForRunner(runners, 1);

        Assert.False(harness.Pause().IsError);
        await harness.WaitUntilAsync(() => harness.Work.State == TaskState.Paused);
        await harness.WaitUntilAsync(() => harness.Pending().Length == 2);

        harness.Resume();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Equal(2, harness.Work.Executions.Count(execution => execution.Request.Step.Value == "第一步"));
        Assert.Single(harness.Work.Executions, execution => execution.Request.Step.Value == "第二步");
        Assert.DoesNotContain(
            harness.Work.JournalEntries,
            entry => entry.Text.Contains("可恢复阻塞", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "内容产出映射为文本端口并放行信号端口")]
    public async Task Content_output_maps_text_and_signal_ports()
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
    public async Task Executor_ports_are_produced_by_the_runner()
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
    public async Task Execution_parameters_keep_port_descriptions()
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
    public async Task Execution_request_and_parameters_exclude_fixed_constant_ports()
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
    public async Task Step_rules_reach_the_running_request()
    {
        ExecutionRuleTable rules = Rules();
        MafStep step = TestFlow.Step("唯一", TestFlow.Factory) with { Rules = rules };
        Harness harness = new(definition: TestFlow.Definition([step], []));

        harness.Start();
        await harness.WaitUntilAsync(() => harness.Work.Completed);

        Assert.Same(rules, Assert.Single(harness.Work.Executions).Request.Rules);
    }

    [Fact(DisplayName = "恢复请求携带同一份规则")]
    public async Task Restore_requests_carry_the_same_rules()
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
    public void Port_mapping_keeps_descriptions()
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
            MafNodeId step,
            string model,
            ExecutionParameterContext context)
        {
            capture(context);

            return new ExecutionInvocation(
                step.ToExecutionStepId(),
                Executor,
                TestFlow.Factory,
                EmptyExecutionParameters.Instance);
        }
    }

    private sealed class RecordingInvocationFactory(List<string> models) : IMafStepInvocationFactory
    {
        public ExecutorIdentity Executor => TestFlow.Executor;

        public ErrorOr<ExecutionInvocation> Create(
            MafNodeId step,
            string model,
            ExecutionParameterContext context)
        {
            models.Add(model);

            return new ExecutionInvocation(
                step.ToExecutionStepId(),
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
                TimeProvider.System);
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
                observer: null,
                time: TimeProvider.System);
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
                ((ITaskFlowContext)Work).Resume();
                Flow.ResumeTask(Work);
                return true;
            });

        internal int Rerun() => Work.UnderLock(() => Flow.Rerun(Work));
    }
}