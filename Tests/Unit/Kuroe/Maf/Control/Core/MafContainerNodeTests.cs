using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Maf.Control.Tests;

/// <summary>容器发布节点与实例：发布来源齐备后发布，门控与触发只抑制发布，同一实例内启动组不重复，下游按容器版本驱动。</summary>
public sealed class MafContainerNodeTests
{
    private static readonly PortName Output = new("输出");
    private static readonly PortName InputName = new("输入");
    private static readonly PortName Result = new("结果");
    private static readonly PortName Gate = new("放行");

    private static readonly MafNodeId Source = new("来源");
    private static readonly MafNodeId Repeat = new("重复");
    private static readonly MafNodeId Member = new("成员");
    private static readonly MafNodeId Successor = new("后继");
    private static readonly MafNodeId GateStep = new("门控");
    private static readonly MafNodeId TriggerStep = new("触发");
    private static readonly MafNodeId ContainerNode = new("容器");
    private static readonly MafNodeId Sink = new("下游");

    private const string SourceOutput = "来源输出";
    private const string RepeatOutput = "重复输出";
    private const string MemberOutput = "成员输出";
    private const string SuccessorOutput = "后继输出";
    private const string SinkOutput = "下游输出";
    private static readonly PortName TriggerPort = new("触发");

    [Theory(DisplayName = "容器发布触发为 true 才发布")]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Container_publish_trigger_controls_publication(bool fires, int expected)
    {
        Recorder recorder = new();

        await RunAsync(TriggerDefinition(), recorder, fires);

        Assert.Equal(expected, recorder.ContainerPublications);
        Assert.Equal(expected == 0 ? 0 : 1, recorder.Inputs(Sink.Value).Count);
    }

    [Fact(DisplayName = "容器按输出来源发布并驱动下游")]
    public async Task Container_publishes_from_output_sources_and_drives_downstream()
    {
        Recorder recorder = new();
        MafFlowDefinition definition = PublishingDefinition(gate: false);

        await RunAsync(definition, recorder);

        IReadOnlyList<IReadOnlyList<MafStepInput>> downstream = recorder.Inputs(Sink.Value);
        var item = Assert.Single(downstream);
        Assert.Equal(MemberOutput, Assert.Single(item).Text);
        Assert.Equal(1, recorder.ContainerPublications);
    }

    [Fact(DisplayName = "门控不满足时容器不发布")]
    public async Task Container_gate_suppresses_publication()
    {
        Recorder recorder = new();
        MafFlowDefinition definition = PublishingDefinition(gate: true);

        await RunAsync(definition, recorder);

        Assert.Equal(0, recorder.ContainerPublications);
        Assert.Empty(recorder.Inputs(Sink.Value));
    }

    [Fact(DisplayName = "同一容器实例内成员启动组只执行一次")]
    public async Task Member_start_group_runs_once_per_instance()
    {
        Recorder recorder = new();
        MafFlowDefinition definition = InstanceDefinition();

        await RunAsync(definition, recorder);

        Assert.Single(recorder.Inputs(Member.Value));
        Assert.Single(recorder.Inputs(Successor.Value));
        Assert.Equal(1, recorder.ContainerPublications);
    }

    [Fact(DisplayName = "容器跨实例发布产生递增版本并再次驱动下游")]
    public async Task Container_publication_revision_increases_across_instances()
    {
        Recorder recorder = new();
        MafFlowDefinition definition = CrossInstanceDefinition();

        await RunAsync(definition, recorder);

        Assert.Equal(2, recorder.Inputs(Member.Value).Count);
        Assert.Equal(2, recorder.Inputs(Successor.Value).Count);
        Assert.Equal(2, recorder.Inputs(Sink.Value).Count);
        Assert.Equal(2, recorder.ContainerPublications);
        Assert.Equal([1L, 2L], recorder.PublicationRevisions);
    }

    [Fact(DisplayName = "无输出容器仍发布版本")]
    public async Task Container_without_outputs_still_publishes()
    {
        Recorder recorder = new();
        MafFlowDefinition definition = InstanceDefinition();
        MafContainer container = Assert.Single(definition.Containers);
        definition = definition with
        {
            Steps = [.. definition.Steps.Where(step => step.Id != Sink)],
            Edges = [.. definition.Edges.Where(edge => edge.From != container.Id)],
            Containers = [container with { Outputs = [] }],
        };

        await RunAsync(definition, recorder);

        Assert.Single(recorder.Inputs(Member.Value));
        Assert.Single(recorder.Inputs(Successor.Value));
        Assert.Equal(1, recorder.ContainerPublications);
    }

    private static MafFlowDefinition PublishingDefinition(bool gate)
    {
        List<MafStep> steps = [Step(Member, true, Output), Step(Successor, true, Output)];
        List<MafEdge> edges = [new(Member, ContainerNode), new(Successor, ContainerNode)];
        if (gate)
        {
            steps.Add(Step(GateStep, true, Gate));
            edges.Add(new MafEdge(GateStep, ContainerNode));
        }

        steps.Add(Step(Sink, false, Result) with
        {
            Inputs = new ContainerInputs(ContainerNode, Result),
        });
        edges.Add(new MafEdge(ContainerNode, Sink));

        MafContainer publish = new(
            ContainerNode,
            ContainerNode.Value,
            [Member, Successor],
            gate
                ? [new MafContainerGate(Gate, null, GateStep, Gate, true, MafTriggerCondition.Positive)]
                : [],
            [new MafContainerOutput(Result, ExecutionPortKind.Text, false, false, Member, Output)])
        {
            Path = MafPath.Of(ContainerNode.Value),
        };

        return new MafFlowDefinition(new FlowName("容器测试"), [], steps, edges)
        {
            Containers = [publish],
        };
    }

    private static MafFlowDefinition InstanceDefinition()
    {
        MafInstanceBoundary boundary = new(
            ContainerNode,
            ContainerNode,
            Source,
            Output,
            ParentIsRoot: true,
            Root: false);

        List<MafStep> steps =
        [
            Step(Source, true, Output),
            Step(Member, false, Output) with
            {
                Inputs = new StartPlans(Source),
                InstanceBoundary = boundary,
            },
            Step(Successor, false, Output) with
            {
                Inputs = new UpstreamPlans(Member),
                InstanceBoundary = boundary,
            },
            Step(Sink, false, Result) with
            {
                Inputs = new ContainerInputs(ContainerNode, Result),
            },
        ];

        MafContainer publish = new(
            ContainerNode,
            ContainerNode.Value,
            [Member, Successor],
            [new MafContainerGate(Output, null, Source, Output, true, MafTriggerCondition.Positive)],
            [new MafContainerOutput(Result, ExecutionPortKind.Text, false, false, Successor, Output)])
        {
            Path = MafPath.Of(ContainerNode.Value),
        };

        return new MafFlowDefinition(
            new FlowName("实例测试"),
            [],
            steps,
            [
                new(Source, Member),
                new(Member, Successor),
                new(Successor, Member),
                new(Member, ContainerNode),
                new(Successor, ContainerNode),
                new(Source, ContainerNode),
                new(ContainerNode, Sink),
            ])
        {
            Containers = [publish],
        };
    }

    private static MafFlowDefinition CrossInstanceDefinition()
    {
        MafInstanceBoundary memberBoundary = new(
            ContainerNode,
            ContainerNode,
            Source,
            Output,
            ParentIsRoot: false,
            Root: false);
        MafInstanceBoundary containerBoundary = new(
            ContainerNode,
            ContainerNode,
            Source,
            Output,
            ParentIsRoot: true,
            Root: false);

        List<MafStep> steps =
        [
            Step(Source, true, Output) with
            {
                Inputs = new LoopStartPlans(Repeat),
                MaxExecutions = 2,
            },
            Step(Repeat, false, Output) with
            {
                Inputs = new UpstreamSignalPlans(Source),
                MaxExecutions = 2,
            },
            Step(Member, false, Output) with
            {
                Inputs = new UpstreamPlans(Source),
                InstanceBoundary = memberBoundary,
            },
            Step(Successor, false, Output) with
            {
                Inputs = new UpstreamPlans(Member),
                InstanceBoundary = memberBoundary,
            },
            Step(Sink, false, Result) with
            {
                Inputs = new ContainerInputs(ContainerNode, Result),
                MaxExecutions = 2,
            },
        ];

        MafContainer publish = new(
            ContainerNode,
            ContainerNode.Value,
            [Member, Successor],
            [new MafContainerGate(Output, null, Source, Output, true, MafTriggerCondition.Positive)],
            [new MafContainerOutput(Result, ExecutionPortKind.Text, false, false, Successor, Output)])
        {
            Path = MafPath.Of(ContainerNode.Value),
            InstanceBoundary = containerBoundary,
        };

        return new MafFlowDefinition(
            new FlowName("跨实例测试"),
            [],
            steps,
            [
                new(Source, Repeat),
                new(Repeat, Source),
                new(Source, Member),
                new(Member, Successor),
                new(Member, ContainerNode),
                new(Successor, ContainerNode),
                new(Source, ContainerNode),
                new(ContainerNode, Sink),
            ])
        {
            Containers = [publish],
        };
    }

    private static MafFlowDefinition TriggerDefinition()
    {
        List<MafStep> steps =
        [
            Step(Member, true, Output),
            SignalStep(TriggerStep, TriggerPort),
            Step(Sink, false, Result) with
            {
                Inputs = new ContainerInputs(ContainerNode, Result),
            },
        ];

        MafContainer publish = new(
            ContainerNode,
            ContainerNode.Value,
            [Member, TriggerStep],
            [],
            [new MafContainerOutput(Result, ExecutionPortKind.Text, false, false, Member, Output)])
        {
            Path = MafPath.Of(ContainerNode.Value),
            PublishTrigger = new MafContainerTrigger(TriggerStep, TriggerPort, ExecutionPortKind.Signal),
        };

        return new MafFlowDefinition(
            new FlowName("触发测试"),
            [],
            steps,
            [
                new(Member, ContainerNode),
                new(TriggerStep, ContainerNode),
                new(ContainerNode, Sink),
            ])
        {
            Containers = [publish],
        };
    }

    private static MafStep Step(MafNodeId id, bool start, PortName? output = null) =>
        new(id, id.Value, output is { } port ? [port] : [], TestFlow.Invocation(TestFlow.Factory), new EmptyInputs())
        {
            StartsOnStart = start,
            OutputPlan = output is { } plan ? [new MafOutputPort(plan, ExecutionPortKind.Text)] : [],
        };

    private static MafStep SignalStep(MafNodeId id, PortName output) =>
        new(id, id.Value, [output], TestFlow.Invocation(TestFlow.Factory), new EmptyInputs())
        {
            StartsOnStart = true,
            OutputPlan = [new MafOutputPort(output, ExecutionPortKind.Signal)],
        };

    private static async Task RunAsync(MafFlowDefinition definition, Recorder recorder, bool triggerFires = true)
    {
        MemoryCheckpoints checkpoints = new();
        SequenceCheckpointIds ids = new();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));

        await using IMafWorkflowRun run = await MafWorkflowRunner.StartAsync(
            definition,
            step => Node(step, recorder, triggerFires),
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

    private static MafStepNode Node(MafStep step, Recorder recorder, bool triggerFires = true) =>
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
                string text;
                if (current.Id == Source)
                {
                    text = SourceOutput;
                }
                else if (current.Id == Repeat)
                {
                    text = RepeatOutput;
                }
                else if (current.Id == Member)
                {
                    text = MemberOutput;
                }
                else if (current.Id == Successor)
                {
                    text = SuccessorOutput;
                }
                else if (current.Id == GateStep)
                {
                    text = string.Empty;
                }
                else
                {
                    text = SinkOutput;
                }
                bool fires = current.Id != GateStep && (current.Id != TriggerStep || triggerFires);
                MafStepOutput[] outputs = [.. current.OutputPorts()
                    .Select(port => new MafStepOutput(current.Id, port.Name, text)
                    {
                        Fires = fires,
                    })];

                return ValueTask.FromResult(MafStepRunResult.Completed(new MafStepMessage(current.Id, outputs)));
            });

    private sealed class EmptyInputs : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context) => [];
    }

    private sealed class ContainerInputs(MafNodeId source, PortName port) : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context)
        {
            MafStepOutput? output = context.Upstream.FirstOrDefault(candidate =>
                candidate.Step == source && candidate.Port == port);

            return
            [
                new MafStepInput(
                    InputName,
                    ExecutionPortKind.Text,
                    Required: true,
                    DefaultText: null,
                    Source: null,
                    SourceKey: null,
                    output?.Text ?? string.Empty,
                    source)
                {
                    Group = 0,
                    UpstreamPort = port,
                },
            ];
        }
    }

    private sealed class StartPlans(MafNodeId source) : IMafStepInputAssembler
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

    private sealed class LoopStartPlans(MafNodeId repeat) : IMafStepInputAssembler
    {
        public IReadOnlyList<MafStepInput> Assemble(MafStepInputContext context) =>
        [
            new MafStepInput(
                InputName,
                ExecutionPortKind.Signal,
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
                ExecutionPortKind.Signal,
                Required: false,
                DefaultText: null,
                Source: null,
                SourceKey: null,
                string.Empty,
                repeat)
            {
                Group = 1,
                Signal = true,
                UpstreamPort = Output,
            },
        ];
    }

    private sealed class UpstreamSignalPlans(MafNodeId source) : IMafStepInputAssembler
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
                    Required: false,
                    DefaultText: null,
                    Source: null,
                    SourceKey: null,
                    output?.Text ?? string.Empty,
                    source)
                {
                    Group = 0,
                    Signal = true,
                    UpstreamPort = Output,
                },
            ];
        }
    }

    private sealed class UpstreamPlans(MafNodeId source) : IMafStepInputAssembler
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
    private sealed class Recorder
    {
        private readonly Lock _gate = new();
        private readonly Dictionary<string, List<IReadOnlyList<MafStepInput>>> _runs = [];
        private readonly List<long> _publicationRevisions = [];

        internal int ContainerPublications { get; private set; }

        internal IReadOnlyList<long> PublicationRevisions
        {
            get
            {
                lock (_gate)
                {
                    return [.. _publicationRevisions];
                }
            }
        }

        internal void Record(MafWorkflowEvent update)
        {
            lock (_gate)
            {
                if (update is MafContainerPublished published)
                {
                    ContainerPublications = Math.Max(ContainerPublications, checked((int)published.Revision.Value));
                    _publicationRevisions.Add(published.Revision.Value);
                }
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
    }
}
