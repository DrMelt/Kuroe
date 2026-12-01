using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Maf.Control.Tests;

/// <summary>步骤节点与开始执行器：多入口、汇合、组 OR、反向触发与单次执行。</summary>
public sealed class MafStepNodeTests
{
    private static readonly PortName Output = new("输出");
    private static readonly PortName InputName = new("输入");

    private const string Source = "来源";
    private const string Target = "目标";

    [Fact(DisplayName = "开始执行器向多个入口发送消息")]
    public async Task Start_executor_starts_every_entry()
    {
        RunRecorder recorder = new();
        MafStep first = Step(Source, new EmptyPlans(), recorder);
        MafStep second = Step(Target, new EmptyPlans(), recorder);
        MafFlowDefinition definition = Definition([first, second], []);

        await RunAsync(definition, recorder);

        Assert.Equal(1, recorder.Count(Source));
        Assert.Equal(1, recorder.Count(Target));
    }

    [Fact(DisplayName = "开始即可启动的步骤不等待上游消息")]
    public async Task Starts_on_start_step_runs_without_an_entry()
    {
        RunRecorder recorder = new();
        MafStep first = Step(Source, new EmptyPlans(), recorder);
        MafStep second = Step(Target, new EmptyPlans(), recorder) with { StartsOnStart = true };
        MafFlowDefinition definition = Definition(
            [first, second],
            [Edge(first.Id, second.Id), Edge(second.Id, first.Id)]);

        await RunAsync(definition, recorder);

        Assert.Equal(1, recorder.Count(Target));
        Assert.Equal(Target, recorder.Order()[0]);
    }

    [Fact(DisplayName = "汇合步骤等待全部组来源并聚合文本")]
    public async Task Join_step_waits_for_all_sources_and_aggregates_text()
    {
        RunRecorder recorder = new();
        MafStep first = Step(Source, new EmptyPlans(), recorder);
        MafStep second = Step(Target, new EmptyPlans(), recorder);
        MafStep join = Step("汇合", new JoinPlans(first.Id, second.Id), recorder);
        MafFlowDefinition definition = Definition(
            [first, second, join],
            [Edge(first.Id, join.Id), Edge(second.Id, join.Id)]);

        await RunAsync(definition, recorder);

        IReadOnlyList<MafStepInput> inputs = Assert.Single(recorder.Inputs("汇合"));
        string[] expected = [Source, Target];
        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            inputs.Select(input => input.Text).Order(StringComparer.Ordinal));
        Assert.Single(recorder.Events.OfType<MafStepStarted>(), started => started.Step.Id.Value == "汇合");
        Assert.Single(recorder.Events.OfType<MafStepCompleted>(), completed => completed.Step.Id.Value == "汇合");
    }

    [Fact(DisplayName = "输入不齐备时不产生步骤执行事件")]
    public async Task A_step_without_ready_inputs_has_no_execution_events()
    {
        RunRecorder recorder = new();
        MafStep silent = new(
            new MafNodeId("静默"),
            "静默",
            [],
            TestFlow.Invocation(TestFlow.Factory),
            new EmptyPlans())
        {
            OutputPlan = [],
        };
        MafStep waiting = Step(
            "等待",
            new JoinPlans(silent.Id, new MafNodeId("缺失")),
            recorder);
        MafFlowDefinition definition = Definition(
            [silent, waiting],
            [Edge(silent.Id, waiting.Id)]);

        await RunAsync(definition, recorder);

        Assert.DoesNotContain(recorder.Events, update =>
            update is MafStepStarted started && started.Step.Id.Value == "等待");
        Assert.DoesNotContain(recorder.Events, update =>
            update is MafStepCompleted completed && completed.Step.Id.Value == "等待");
    }

    [Fact(DisplayName = "外部激活只响应开始消息")]
    public async Task External_step_runs_only_from_the_start_message()
    {
        RunRecorder recorder = new();
        MafStep source = Step("来源", new EmptyPlans(), recorder);
        MafStep external = Step("外部", new EmptyPlans(), recorder) with
        {
            ExternalStart = true,
            StartsOnStart = true,
        };
        MafFlowDefinition definition = Definition(
            [source, external],
            [Edge(source.Id, external.Id)]);

        await RunAsync(definition, recorder);

        Assert.Equal(1, recorder.Count("外部"));
        Assert.Single(recorder.Events.OfType<MafStepStarted>(), started => started.Step.Id.Value == "外部");
        Assert.Single(recorder.Events.OfType<MafStepCompleted>(), completed => completed.Step.Id.Value == "外部");
    }

    [Fact(DisplayName = "步骤失败产生失败事件且不产生完成事件")]
    public async Task A_failed_step_reports_failure_without_completion()
    {
        RunRecorder recorder = new(failure: "执行失败");
        MafStep step = Step("失败", new EmptyPlans(), recorder);
        MafFlowDefinition definition = Definition([step], []);

        await RunAsync(definition, recorder);

        Assert.Contains(recorder.Events, update =>
            update is MafStepFailed failed
            && failed.Step.Id.Value == "失败"
            && failed.Reason.Contains("执行失败", StringComparison.Ordinal));
        Assert.DoesNotContain(recorder.Events, update =>
            update is MafStepCompleted completed && completed.Step.Id.Value == "失败");
    }

    [Fact(DisplayName = "状态键区分包含分隔符的不同绑定")]
    public void State_keys_do_not_collide_on_separators()
    {
        Assert.NotEqual(
            MafStateKey.Binding("a|b", "c", string.Empty),
            MafStateKey.Binding("a", "b|c", string.Empty));
    }

    [Fact(DisplayName = "组 OR 先满足的组启动步骤且只执行一次")]
    public async Task Group_or_starts_once_from_the_first_ready_group()
    {
        RunRecorder recorder = new();
        MafStep first = Step(Source, new EmptyPlans(), recorder);
        MafStep second = Step(Target, new EmptyPlans(), recorder);
        MafStep join = Step("选择", new JoinPlans(first.Id, second.Id, orGroups: true), recorder);
        MafFlowDefinition definition = Definition(
            [first, second, join],
            [Edge(first.Id, join.Id), Edge(second.Id, join.Id)]);

        await RunAsync(definition, recorder);

        IReadOnlyList<MafStepInput> inputs = Assert.Single(recorder.Inputs("选择"));
        Assert.Equal(Source, Assert.Single(inputs).Text);
        Assert.Equal(1, recorder.Count("选择"));
    }

    [Fact(DisplayName = "Context 输出透传到下游输入")]
    public async Task Context_output_reaches_downstream_input()
    {
        RunRecorder recorder = new(context: [new MafContextValue(Output, "上下文值", "开始")]);
        MafStep first = Step(Source, new EmptyPlans(), recorder, ExecutionPortKind.Context);
        MafStep second = Step(Target, new ContextPlans(first.Id), recorder);
        MafFlowDefinition definition = Definition(
            [first, second],
            [Edge(first.Id, second.Id)]);

        await RunAsync(definition, recorder);

        MafStepInput input = Assert.Single(Assert.Single(recorder.Inputs(Target)));
        Assert.Equal("上下文值", input.Text);
        MafContextValue value = Assert.Single(input.Context);
        Assert.Equal("上下文值", value.Text);
        Assert.Equal("开始", value.Source);
    }

    [Fact(DisplayName = "反向触发条件接受未触发的来源")]
    public async Task Negative_condition_accepts_a_source_that_does_not_fire()
    {
        RunRecorder recorder = new(fires: false);
        MafStep first = Step(Source, new EmptyPlans(), recorder);
        MafStep second = Step(Target, new EmptyPlans(), recorder);
        MafStep join = Step(
            "汇合",
            new JoinPlans(first.Id, second.Id, negative: true),
            recorder);
        MafFlowDefinition definition = Definition(
            [first, second, join],
            [Edge(first.Id, join.Id), Edge(second.Id, join.Id)]);

        await RunAsync(definition, recorder);

        Assert.Equal(1, recorder.Count("汇合"));
        Assert.All(
            Assert.Single(recorder.Inputs("汇合")),
            input => Assert.Equal(MafTriggerCondition.Negative, input.Condition));
    }

    [Fact(DisplayName = "非触发输入不按来源触发位抑制")]
    public async Task Non_trigger_input_ignores_fires()
    {
        RunRecorder recorder = new(fires: false);
        MafStep source = Step("来源", new EmptyPlans(), recorder);
        MafStep target = Step("下游", new UpstreamPlan(source.Id), recorder);
        MafFlowDefinition definition = Definition([source, target], [Edge(source.Id, target.Id)]);

        await RunAsync(definition, recorder);

        Assert.Equal(1, recorder.Count("下游"));
    }

    [Fact(DisplayName = "环按执行上限重复推进")]
    public async Task Loop_runs_until_the_execution_limit()
    {
        RunRecorder recorder = new();
        MafStep first = Step(Source, new LoopPlans(start: false, upstream: new MafNodeId(Target)), recorder, max: 2);
        MafStep second = Step(Target, new LoopPlans(start: true, upstream: first.Id), recorder, max: 2) with
        {
            StartsOnStart = true,
        };
        MafFlowDefinition definition = Definition(
            [first, second],
            [Edge(first.Id, second.Id), Edge(second.Id, first.Id)]);

        await RunAsync(definition, recorder);

        Assert.True(recorder.Count(Source) == 2, $"{Source} {recorder.Count(Source)} {Target} {recorder.Count(Target)}");
        Assert.Equal(2, recorder.Count(Target));
    }

    [Fact(DisplayName = "开始信号与上游输入同组时由开始版本驱动")]
    public async Task Start_signal_with_an_upstream_input_drives_the_group()
    {
        RunRecorder recorder = new();
        MafStep source = Step("来源", new EmptyPlans(), recorder);
        MafStep target = Step("等待", new StartSignalPlans(source.Id), recorder);
        MafFlowDefinition definition = Definition([source, target], [Edge(source.Id, target.Id)]);

        await RunAsync(definition, recorder);

        Assert.Equal(1, recorder.Count("等待"));
        MafStepInput[] inputs = [.. Assert.Single(recorder.Inputs("等待"))];
        Assert.Contains(inputs, input => input.Kind == ExecutionPortKind.Signal);
        Assert.Contains(inputs, input => input.UpstreamNode == source.Id);
    }

    private static MafStep Step(
        string id,
        IMafStepInputAssembler inputs,
        RunRecorder recorder,
        ExecutionPortKind kind = ExecutionPortKind.Text,
        int max = 1)
    {
        _ = recorder;

        return new MafStep(
            new MafNodeId(id),
            id,
            [Output],
            TestFlow.Invocation(TestFlow.Factory),
            inputs)
        {
            OutputPlan = [new MafOutputPort(Output, kind)],
            MaxExecutions = max,
        };
    }

    private static MafFlowDefinition Definition(
        IReadOnlyList<MafStep> steps,
        IReadOnlyList<MafEdge> edges) =>
        new(
            new FlowName("节点测试"),
            [new MafStartPort(MafFlowDefinition.ModelPort)],
            steps,
            edges);

    private static MafEdge Edge(MafNodeId from, MafNodeId to) => new(from, to);

    private static async Task RunAsync(MafFlowDefinition definition, RunRecorder recorder)
    {
        MemoryCheckpoints checkpoints = new();
        SequenceCheckpointIds ids = new();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));

        await using IMafWorkflowRun run = await MafWorkflowRunner.StartAsync(
            definition,
            step => Node(step, recorder),
            container => new MafContainerNode(container),
            "test",
            checkpoints,
            ids,
            timeout.Token).ConfigureAwait(false);

        await foreach (MafWorkflowEvent update in run.WatchAsync(timeout.Token).ConfigureAwait(false))
        {
            recorder.Record(update);
        }
    }

    private static MafStepNode Node(MafStep step, RunRecorder recorder) =>
        new(
            step,
            upstream => step.Inputs.Assemble(new MafStepInputContext(
                new ExecutionOwnerId("1"),
                step.Id,
                upstream,
                new Dictionary<PortName, string>(),
                "test-model")),
            (current, inputs, _, _) =>
            {
                recorder.Record(current.Id, inputs);
                if (recorder.Failure is { } failure)
                {
                    return ValueTask.FromResult(MafStepRunResult.Failed(failure));
                }

                string text = current.OutputPlan is [var first, ..] && first.Kind == ExecutionPortKind.Context
                    ? string.Join("\n\n", recorder.Context.Select(value => value.Text))
                    : current.Id.Value;

                return ValueTask.FromResult(MafStepRunResult.Completed(new MafStepMessage(
                    current.Id,
                    [
                        new MafStepOutput(current.Id, Output, text)
                        {
                            Fires = recorder.Fires,
                            Context = recorder.Context,
                        },
                    ])));
            });

    private sealed class RunRecorder(
        bool fires = true,
        IReadOnlyList<MafContextValue>? context = null,
        string? failure = null)
    {
        private readonly Lock _gate = new();
        private readonly Dictionary<string, List<IReadOnlyList<MafStepInput>>> _runs = [];
        private readonly List<string> _order = [];
        private readonly List<MafWorkflowEvent> _events = [];

        internal bool Fires { get; } = fires;

        internal IReadOnlyList<MafContextValue> Context { get; } = context ?? [];

        internal string? Failure { get; } = failure;

        internal IReadOnlyList<MafWorkflowEvent> Events
        {
            get
            {
                lock (_gate)
                {
                    return [.. _events];
                }
            }
        }

        internal void Record(MafWorkflowEvent update)
        {
            lock (_gate)
            {
                _events.Add(update);
            }
        }

        internal void Record(MafNodeId step, IReadOnlyList<MafStepInput> inputs)
        {
            lock (_gate)
            {
                if (!_runs.TryGetValue(step.Value, out List<IReadOnlyList<MafStepInput>>? values))
                {
                    values = [];
                    _runs[step.Value] = values;
                }

                values.Add(inputs);
                _order.Add(step.Value);
            }
        }

        internal int Count(string step)
        {
            lock (_gate)
            {
                return _runs.TryGetValue(step, out List<IReadOnlyList<MafStepInput>>? values) ? values.Count : 0;
            }
        }

        internal IReadOnlyList<IReadOnlyList<MafStepInput>> Inputs(string step)
        {
            lock (_gate)
            {
                return _runs.TryGetValue(step, out List<IReadOnlyList<MafStepInput>>? values)
                    ? [.. values]
                    : [];
            }
        }

        internal IReadOnlyList<string> Order()
        {
            lock (_gate)
            {
                return [.. _order];
            }
        }
    }

    private sealed class EmptyPlans : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context) => [];
    }

    private sealed class ContextPlans(MafNodeId source) : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context)
        {
            MafStepOutput? output = context.Upstream.FirstOrDefault(candidate =>
                candidate.Step == source && candidate.Port == Output);

            return
            [
                new MafStepInput(
                    InputName,
                    ExecutionPortKind.Context,
                    ExecutionPortRole.Content,
                    Required: true,
                    DefaultText: null,
                    Source: "开始",
                    SourceKey: null,
                    output?.Text ?? string.Empty,
                    source)
                {
                    Group = 0,
                    UpstreamPort = Output,
                    Context = output?.Context ?? [],
                },
            ];
        }
    }

    private sealed class JoinPlans(
        MafNodeId first,
        MafNodeId second,
        bool orGroups = false,
        bool negative = false) : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context) =>
        [
            Input(context, first, 0),
            Input(context, second, orGroups ? 1 : 0),
        ];

        private MafStepInput Input(MafStepInputContext context, MafNodeId source, int group)
        {
            MafStepOutput? output = context.Upstream.FirstOrDefault(candidate =>
                candidate.Step == source && candidate.Port == Output);

            return new MafStepInput(
                InputName,
                ExecutionPortKind.Text,
                ExecutionPortRole.Content,
                Required: true,
                DefaultText: null,
                Source: null,
                SourceKey: null,
                output?.Text ?? string.Empty,
                source)
            {
                Group = group,
                UpstreamPort = Output,
                Condition = negative ? MafTriggerCondition.Negative : MafTriggerCondition.Positive,
                CarriesTrigger = negative,
            };
        }
    }

    private sealed class StartSignalPlans(MafNodeId source) : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context)
        {
            MafStepOutput? output = context.Upstream.FirstOrDefault(candidate =>
                candidate.Step == source && candidate.Port == Output);

            return
            [
                new MafStepInput(
                    InputName,
                    ExecutionPortKind.Signal,
                    ExecutionPortRole.Control,
                    Required: false,
                    DefaultText: null,
                    Source: "开始",
                    SourceKey: null,
                    "开始",
                    UpstreamNode: null)
                {
                    Group = 0,
                    Signal = true,
                },
                new MafStepInput(
                    InputName,
                    ExecutionPortKind.Text,
                    ExecutionPortRole.Content,
                    Required: true,
                    DefaultText: null,
                    Source: null,
                    SourceKey: null,
                    output?.Text ?? string.Empty,
                    source)
                {
                    Group = 0,
                    UpstreamPort = Output,
                },
            ];
        }
    }

    private sealed class UpstreamPlan(MafNodeId source) : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context)
        {
            MafStepOutput? output = context.Upstream.FirstOrDefault(candidate =>
                candidate.Step == source && candidate.Port == Output);

            return
            [
                new MafStepInput(
                    InputName,
                    ExecutionPortKind.Text,
                    ExecutionPortRole.Content,
                    Required: true,
                    DefaultText: null,
                    Source: null,
                    SourceKey: null,
                    output?.Text ?? string.Empty,
                    source)
                {
                    Group = 0,
                    UpstreamPort = Output,
                },
            ];
        }
    }

    private sealed class LoopPlans(bool start, MafNodeId upstream) : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context)
        {
            MafStepOutput? output = context.Upstream.FirstOrDefault(candidate =>
                candidate.Step == upstream && candidate.Port == Output);
            List<MafStepInput> inputs = [];
            if (start)
            {
                inputs.Add(StartInput());
            }

            inputs.Add(UpstreamInput(output));
            return inputs;
        }

        private static MafStepInput StartInput() =>
            new(
                InputName,
                ExecutionPortKind.Text,
                ExecutionPortRole.Content,
                Required: true,
                DefaultText: null,
                Source: "开始",
                SourceKey: null,
                "开始",
                UpstreamNode: null)
            {
                Group = 0,
            };

        private MafStepInput UpstreamInput(MafStepOutput? output) =>
            new(
                InputName,
                ExecutionPortKind.Text,
                ExecutionPortRole.Content,
                Required: true,
                DefaultText: null,
                Source: null,
                SourceKey: null,
                output?.Text ?? string.Empty,
                upstream)
            {
                Group = 1,
                UpstreamPort = Output,
            };
    }

    private sealed class MemoryCheckpoints : IMafWorkflowCheckpoints
    {
        public MafWorkflowCheckpoint? Load() => null;

        public void Save(MafWorkflowCheckpoint checkpoint)
        {
        }
    }

    private sealed class SequenceCheckpointIds : ICheckpointIdSource
    {
        private int _value;

        public string Next() => $"检查点-{++_value}";
    }
}