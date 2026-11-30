using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Maf.Control.Tests;

/// <summary>容器发布节点：成员齐备后发布，门控只抑制发布，下游按容器版本驱动。</summary>
public sealed class MafContainerNodeTests
{
    private static readonly PortName Output = new("输出");
    private static readonly PortName InputName = new("输入");
    private static readonly PortName Result = new("结果");
    private static readonly PortName Gate = new("放行");

    [Fact(DisplayName = "容器等全部成员后发布并驱动下游")]
    public async Task Container_publishes_after_all_members_and_drives_downstream()
    {
        Recorder recorder = new();
        MafFlowDefinition definition = Definition(gate: false);

        await RunAsync(definition, recorder);

        IReadOnlyList<IReadOnlyList<MafStepInput>> downstream = recorder.Inputs("下游");
        var item = Assert.Single(downstream);
        Assert.Equal("甲值", Assert.Single(item).Text);
        Assert.Equal(1, recorder.ContainerPublications);
    }

    [Fact(DisplayName = "门控不满足时容器不发布")]
    public async Task Container_gate_suppresses_publication()
    {
        Recorder recorder = new();
        MafFlowDefinition definition = Definition(gate: true);

        await RunAsync(definition, recorder);

        Assert.Equal(0, recorder.ContainerPublications);
        Assert.Empty(recorder.Inputs("下游"));
    }

    private static MafFlowDefinition Definition(bool gate)
    {
        MafNodeId first = new("甲");
        MafNodeId second = new("乙");
        MafNodeId gateStep = new("闸门");
        MafNodeId container = new("容器");
        MafNodeId downstream = new("下游");
        List<MafStep> steps = [Step(first, "甲", true, Output), Step(second, "乙", true, Output)];
        List<MafEdge> edges = [new(first, container), new(second, container)];
        if (gate)
        {
            steps.Add(Step(gateStep, "闸门", true, Gate));
            edges.Add(new MafEdge(gateStep, container));
        }

        steps.Add(Step(downstream, "下游", false, Result) with
        {
            Inputs = new ContainerInputs(container, Result),
        });
        edges.Add(new MafEdge(container, downstream));

        MafContainer publish = new(
            container,
            "容器",
            [first, second],
            gate
                ? [new MafContainerGate(Gate, null, gateStep, Gate, true, MafTriggerCondition.Positive)]
                : [],
            [new MafContainerOutput(Result, ExecutionPortKind.Text, false, false, first, Output)])
        {
            Path = MafPath.Of("容器"),
            Publishes = true,
        };

        return new MafFlowDefinition(new FlowName("容器测试"), [], steps, edges)
        {
            Containers = [publish],
        };
    }

    private static MafStep Step(MafNodeId id, string label, bool start, PortName? output = null) =>
        new(id, label, output is { } port ? [port] : [], TestFlow.Invocation(TestFlow.Factory), new EmptyInputs())
        {
            StartsOnStart = start,
            OutputPlan = output is { } plan ? [new MafOutputPort(plan, ExecutionPortKind.Text)] : [],
        };

    private static async Task RunAsync(MafFlowDefinition definition, Recorder recorder)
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

    private static MafStepNode Node(MafStep step, Recorder recorder) =>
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
                string text = current.Id.Value switch
                {
                    "甲" => "甲值",
                    "乙" => "乙值",
                    "闸门" => string.Empty,
                    _ => "下游值",
                };
                MafStepOutput[] outputs = [.. current.OutputPorts()
                    .Select(port => new MafStepOutput(current.Id, port.Name, text)
                    {
                        Fires = current.Id.Value != "闸门",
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
                    ExecutionPortRole.Content,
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

        internal int ContainerPublications { get; private set; }

        internal void Record(MafWorkflowEvent update)
        {
            lock (_gate)
            {
                if (update is MafContainerPublished published) { ContainerPublications = Math.Max(ContainerPublications, published.Count); }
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
