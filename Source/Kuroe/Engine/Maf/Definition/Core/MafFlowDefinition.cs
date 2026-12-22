using ErrorOr;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Maf.Definition;

/// <summary>MAF 流程定义：流程名、开始端口、步骤、容器发布节点与连接。定义由宿主以代码给出或由流程描述装配。</summary>
public sealed record MafFlowDefinition(
    FlowName Name,
    IReadOnlyList<MafStartPort> StartPorts,
    IReadOnlyList<MafStep> Steps,
    IReadOnlyList<MafEdge> Edges)
{
    /// <summary>执行使用的模型开始端口名。</summary>
    public static PortName ModelPort { get; } = new("MODEL_NAME");

    /// <summary>流程定义指纹，文档装配给出，代码定义未给出时为空。</summary>
    public string? Fingerprint { get; init; }

    /// <summary>开始执行器的保留标识，节点标识不能与它相同。</summary>
    public const string StartExecutorId = "__maf_start";

    /// <summary>流程说明。</summary>
    public string? Description { get; init; }

    /// <summary>容器发布节点。容器不建立执行，按发布来源齐备、门控与触发发布输出。</summary>
    public IReadOnlyList<MafContainer> Containers { get; init; } = [];

    /// <summary>流程是否需要流程级模型：任一步骤声明模型端口且模型来自流程级模型时需要。</summary>
    public bool RequiresModel => Steps.Any(step => step.ModelPort is not null && step.NeedsFlowModel);

    /// <summary>入口步骤：没有入边的步骤，按步骤声明序。</summary>
    public IReadOnlyList<MafStep> Entries() =>
        [.. Steps.Where(step => Edges.All(edge => edge.To != step.Id))];

    /// <summary>初始步骤：开始执行器发送初始消息的步骤，包含入口步骤与开始即可启动的步骤。</summary>
    public IReadOnlyList<MafStep> StartSteps() =>
        [
            .. Steps
                .Where(step => step.StartsOnStart || Edges.All(edge => edge.To != step.Id))
                .DistinctBy(step => step.Id),
        ];

    /// <summary>按节点标识取步骤，不存在时为空。</summary>
    public MafStep? Find(MafNodeId id) =>
        Steps.FirstOrDefault(step => step.Id == id);

    /// <summary>按节点标识文本取步骤，不存在时为空。</summary>
    public MafStep? Find(string id) =>
        Steps.FirstOrDefault(step => step.Id.Value == id);

    /// <summary>按节点标识取容器发布节点，不存在时为空。</summary>
    public MafContainer? FindContainer(MafNodeId id) =>
        Containers.FirstOrDefault(container => container.Id == id);

    /// <summary>校验流程结构：步骤与输出端口、连接端点、入口存在、全部步骤从任一入口可达、开始端口声明。</summary>
    public IReadOnlyList<Error> Validate()
    {
        List<Error> errors = [];
        if (Steps.Count == 0)
        {
            errors.Add(FlowErrors.Body(Name.Value, "没有步骤。"));
        }

        HashSet<MafNodeId> ids = [];
        foreach (MafStep step in Steps)
        {
            ErrorOr<MafNodeId> id = MafNodeId.Create(step.Id.Value);
            if (id.IsError)
            {
                errors.Add(id.FirstError);
                continue;
            }

            if (step.Id.Value == StartExecutorId)
            {
                errors.Add(FlowErrors.Body(Name.Value, $"节点标识「{step.Id.Value}」是保留标识。"));
            }

            if (!ids.Add(step.Id))
            {
                errors.Add(FlowErrors.Body(Name.Value, $"节点标识「{step.Id.Value}」重复。"));
            }

            if (step.Outputs.Any(port => string.IsNullOrWhiteSpace(port.Value)))
            {
                errors.Add(FlowErrors.Body(Name.Value, $"步骤「{step.Id.Value}」的输出端口名不合法。"));
            }

            if (step.Outputs.GroupBy(port => port).Any(group => group.Count() > 1))
            {
                errors.Add(FlowErrors.Body(Name.Value, $"步骤「{step.Id.Value}」的输出端口重复。"));
            }

            foreach (PortName port in step.OutputPorts().UnproducedPorts(step.Rules))
            {
                errors.Add(FlowErrors.Body(Name.Value,
                    $"步骤「{step.Id.Value}」的输出校验规则引用了不由执行产出的端口「{port}」。"));
            }
        }

        HashSet<MafNodeId> known = [.. ids, .. Containers.Select(container => container.Id)];
        HashSet<MafNodeId> all = [.. ids];
        foreach (MafContainer container in Containers)
        {
            ErrorOr<MafNodeId> id = MafNodeId.Create(container.Id.Value);
            if (id.IsError)
            {
                errors.Add(id.FirstError);
                continue;
            }

            if (container.Id.Value == StartExecutorId)
            {
                errors.Add(FlowErrors.Body(Name.Value, $"节点标识「{container.Id.Value}」是保留标识。"));
            }

            if (!all.Add(container.Id))
            {
                errors.Add(FlowErrors.Body(Name.Value, $"节点标识「{container.Id.Value}」重复。"));
            }
            else
            {
                ids.Add(container.Id);
            }

            if (container.Members.Count == 0)
            {
                errors.Add(FlowErrors.Body(Name.Value, $"容器「{container.Id.Value}」没有直接成员。"));
            }

            foreach (MafNodeId member in container.Members.Where(member => !Steps.Any(step => step.Id == member)
                && Containers.All(candidate => candidate.Id != member)))
            {
                errors.Add(FlowErrors.Body(Name.Value,
                    $"容器「{container.Id.Value}」的成员「{member.Value}」不在流程中。"));
            }

            if (container.Outputs.GroupBy(output => output.Port).Any(group => group.Count() > 1))
            {
                errors.Add(FlowErrors.Body(Name.Value, $"容器「{container.Id.Value}」的输出端口重复。"));
            }

            foreach (MafContainerOutput output in container.Outputs.Where(output => !output.Constant))
            {
                if (output.SourceNode is not { } source || output.SourcePort is null)
                {
                    errors.Add(FlowErrors.Body(Name.Value,
                        $"容器「{container.Id.Value}」的动态输出「{output.Port}」没有来源。"));
                }
                else if (!known.Contains(source))
                {
                    errors.Add(FlowErrors.Body(Name.Value,
                        $"容器「{container.Id.Value}」的动态输出「{output.Port}」来源「{source.Value}」不在流程中。"));
                }
            }

            foreach (MafContainerGate gate in container.Gates.Where(gate => gate.StartPort is null))
            {
                if (gate.UpstreamNode is not { } source || gate.UpstreamPort is null)
                {
                    errors.Add(FlowErrors.Body(Name.Value,
                        $"容器「{container.Id.Value}」的门控「{gate.Port}」没有来源。"));
                }
                else if (!known.Contains(source))
                {
                    errors.Add(FlowErrors.Body(Name.Value,
                        $"容器「{container.Id.Value}」的门控「{gate.Port}」来源「{source.Value}」不在流程中。"));
                }
            }

            if (container.PublishTrigger is { } trigger && !known.Contains(trigger.SourceNode))
            {
                errors.Add(FlowErrors.Body(Name.Value,
                    $"容器「{container.Id.Value}」的发布触发来源「{trigger.SourceNode.Value}」不在流程中。"));
            }
        }

        foreach (MafEdge edge in Edges)
        {
            if (!ids.Contains(edge.From))
            {
                errors.Add(FlowErrors.Body(Name.Value, $"连接起点「{edge.From.Value}」不在流程中。"));
            }

            if (!ids.Contains(edge.To))
            {
                errors.Add(FlowErrors.Body(Name.Value, $"连接终点「{edge.To.Value}」不在流程中。"));
            }
        }

        IReadOnlyList<MafStep> starts = StartSteps();
        if (starts.Count == 0)
        {
            errors.Add(FlowErrors.Body(Name.Value, "流程没有初始步骤。"));
        }

        if (starts.Count > 0 && errors.Count == 0)
        {
            foreach (MafNodeId unreachable in Unreachable(starts.Select(step => step.Id), ids))
            {
                errors.Add(FlowErrors.Body(Name.Value, $"节点「{unreachable.Value}」从初始步骤不可达。"));
            }
        }

        if (StartPorts.Any(port => string.IsNullOrWhiteSpace(port.Name.Value)))
        {
            errors.Add(FlowErrors.Body(Name.Value, "开始端口名不合法。"));
        }

        if (StartPorts.GroupBy(port => port.Name).Any(group => group.Count() > 1))
        {
            errors.Add(FlowErrors.Body(Name.Value, "开始端口重复。"));
        }

        if (RequiresModel && StartPorts.All(port => port.Name != ModelPort))
        {
            errors.Add(FlowErrors.Body(Name.Value, $"没有开始端口「{ModelPort}」。"));
        }

        return errors;
    }

    /// <summary>步骤中从入口不可达的标识。</summary>
    private IEnumerable<MafNodeId> Unreachable(IEnumerable<MafNodeId> entries, HashSet<MafNodeId> ids)
    {
        HashSet<MafNodeId> reached = [.. entries];
        bool grew = true;
        while (grew)
        {
            grew = false;
            foreach (MafEdge edge in Edges.Where(edge => reached.Contains(edge.From)))
            {
                grew |= reached.Add(edge.To);
            }
        }

        return ids.Where(id => !reached.Contains(id));
    }
}

/// <summary>MAF 流程的开始端口。</summary>
public sealed record MafStartPort(PortName Name, string? Default = null)
{
    /// <summary>端口取值种类。</summary>
    public ExecutionPortKind Kind { get; init; } = ExecutionPortKind.Text;

    /// <summary>端口类型名，展示使用。</summary>
    public string? TypeName { get; init; }

    /// <summary>端口承载内容的说明，未写时为空。</summary>
    public string? Description { get; init; }

    /// <summary>端口模式。</summary>
    public MafPortMode Mode { get; init; } = MafPortMode.Plain;

    /// <summary>提交时是否要求给出取值。不承载内容的开始端口自动放行。</summary>
    public bool RequiresInput { get; init; } = true;

    /// <summary>固定值。给出时端口是装配期常量，不接受提交与宿主绑定。</summary>
    public string? Value { get; init; }
}

/// <summary>MAF 流程的步骤：节点标识、标签、输出端口、执行装配工厂与输入装配。
/// 节点标识同时是执行步骤标识；步骤的输入由输入装配按上游产出与流程开始输入给出。</summary>
public sealed record MafStep(
    MafNodeId Id,
    string Label,
    IReadOnlyList<PortName> Outputs,
    IMafStepInvocationFactory InvocationFactory,
    IMafStepInputAssembler Inputs)
{
    /// <summary>步骤对应的执行步骤标识。</summary>
    public ExecutionStepId ExecutionStepId => Id.ToExecutionStepId();

    /// <summary>节点类型名，展示使用。</summary>
    public string? Kind { get; init; }

    /// <summary>步骤输入端口声明，展示使用。</summary>
    public IReadOnlyList<MafInputPort> InputPorts { get; init; } = [];

    /// <summary>节点类型给出的属性，展示使用。</summary>
    public IReadOnlyList<MafNodeAttributeEntry> Attributes { get; init; } = [];

    /// <summary>模型来源描述，步骤不需要模型时为空。</summary>
    public string? ModelSource { get; init; }

    /// <summary>步骤在来源流程中的路径，未给出时按标签构造单段路径。</summary>
    public MafPath Path { get; init; } = MafPath.Of(Label);

    /// <summary>实例边界，根级步骤为空。</summary>
    public MafInstanceBoundary? InstanceBoundary { get; init; }

    /// <summary>所属容器的展示路径，根级步骤为空。</summary>
    public string? GroupPath => Path.Parent?.Value;

    /// <summary>输出端口计划，未给出时由 <see cref="Outputs"/> 按文本端口补齐。</summary>
    public IReadOnlyList<MafOutputPort> OutputPlan { get; init; } = [];

    /// <summary>步骤使用的模型端口，类型不需要模型时为空。</summary>
    public PortName? ModelPort { get; init; }

    /// <summary>步骤的模型是否来自流程级模型。为真时流程要求开始端口并提供模型值；为假时模型来自步骤输入。</summary>
    public bool NeedsFlowModel { get; init; } = true;

    /// <summary>步骤在任务启动时即可评估：存在只由开始输入组成的启动组。</summary>
    public bool StartsOnStart { get; init; }

    /// <summary>步骤由外部激活启动，不受启动组驱动。</summary>
    public bool ExternalStart { get; init; }

    /// <summary>同一执行路径的最高执行次数，达到后不再启动新执行。</summary>
    public int MaxExecutions { get; init; } = 1;

    /// <summary>步骤的产出模式。</summary>
    public MafEmission Emission { get; init; } = MafEmission.Repeated;

    /// <summary>步骤的输出校验规则表，未声明规则时为空。运行与恢复都把同一份规则交给执行请求。</summary>
    public ExecutionRuleTable? Rules { get; init; }

    /// <summary>生效的输出端口计划：未显式给出时把 <see cref="Outputs"/> 按文本端口补齐。</summary>
    public IReadOnlyList<MafOutputPort> OutputPorts() =>
        OutputPlan.Count > 0
            ? OutputPlan
            : [.. Outputs.Select(port => new MafOutputPort(port, ExecutionPortKind.Text))];
}

/// <summary>节点之间的连接。</summary>
public sealed record MafEdge(MafNodeId From, MafNodeId To);