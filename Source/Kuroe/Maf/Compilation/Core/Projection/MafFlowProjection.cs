using ErrorOr;
using Kuroe.FlowDescription.Definition.Shared.Flow;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.FlowDescription.Semantics.Shared;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Compilation.Shared;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Compilation.Projection;

/// <summary>单条流程的 MAF 投影：从语言解析结果建立步骤、输入计划与连接，保留目标结构诊断。</summary>
internal static class MafFlowProjection
{
    private const char Segment = '·';

    /// <summary>把语言解析完成的流程投影为 MAF 流程定义。</summary>
    internal static ErrorOr<MafFlowDefinition> Project(
        FlowSemantics compilation,
        IMafNodeExecutions executions)
    {
        FlowDefinition flow = compilation.Definition;
        List<Error> errors = [];
        List<FlowSemanticNode> executables = [.. compilation.Executables];

        if (executables.Count == 0)
        {
            return [FlowErrors.Body(flow.Name.Value, "流程没有执行节点，无法装配成 MAF 步骤。")];
        }

        Dictionary<NodePath, MafStepId> ids = StepIds(executables, flow.Name, errors);
        CheckContainers(compilation, flow.Name, errors);
        Dictionary<NodePath, MafStepPlan> plans = Plans(executables, compilation.Activations, flow, ids, errors);
        HashSet<NodePath> flowModelSteps =
        [
            .. executables
                .Where(executable => NeedsFlowModel(executable, plans.GetValueOrDefault(executable.Path)))
                .Select(executable => executable.Path),
        ];
        IReadOnlyList<MafStartPort> startPorts = StartPorts(flow, flowModelSteps.Count > 0, errors);

        List<MafStep> steps = [];
        List<MafEdge> edges = [];
        foreach (FlowSemanticNode executable in executables)
        {
            if (!ids.TryGetValue(executable.Path, out MafStepId id)
                || !plans.TryGetValue(executable.Path, out MafStepPlan? plan)
                || executable.Spec.Type is not { } type)
            {
                continue;
            }

            IExecutionBinder? binder = executions.Execution(type);
            if (binder is null)
            {
                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"节点 {executable.Path} 的类型 {type.Kind.Value} 没有执行器绑定。"));
                continue;
            }

            IReadOnlyList<Port> outputs = executable.Spec.Outputs;
            NodeEmission emission = executable.Spec.Spec?.Emission ?? NodeEmission.Repeated;
            steps.Add(new MafStep(
                id,
                executable.Spec.Label.Value,
                [.. PortRules.RequiringSubmission(outputs, emission).Select(port => port.Name)],
                new MafStepInvocation(binder),
                new MafStepInputAssembler(plan.Inputs))
            {
                ModelPort = type.ModelPort,
                NeedsFlowModel = flowModelSteps.Contains(executable.Path),
                StartsOnStart = plan.StartsOnStart,
                ExternalStart = plan.ExternalStart,
                MaxExecutions = plan.MaxExecutions,
                Emission = plan.Emission,
                OutputProjection = executions.Projection(type),
                OutputPlan =
                [
                    .. outputs.Select(port => new MafOutputPort(
                        port.Name,
                        KindOf(port.Type),
                        port.Trigger,
                        PortRules.RequiresSubmission(port, emission))),
                ],
            });

            foreach (MafStepId upstream in plan.Upstreams)
            {
                edges.Add(new MafEdge(upstream, id));
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        MafFlowDefinition definition = new(flow.Name, startPorts, steps, edges)
        {
            Description = flow.Description,
        };

        if (definition.Validate() is { Count: > 0 } invalid)
        {
            return [.. invalid];
        }

        return definition;
    }

    private static Dictionary<NodePath, MafStepId> StepIds(
        IReadOnlyList<FlowSemanticNode> executables,
        FlowName name,
        List<Error> errors)
    {
        Dictionary<NodePath, MafStepId> ids = [];
        Dictionary<string, NodePath> used = [];
        IEnumerable<(NodePath Path, string Value)> entries = executables.Select(executable =>
            (executable.Path, string.Join(Segment, executable.Path.Levels.Select(level => level.Value))));
        foreach ((NodePath path, string value) in entries)
        {
            if (!used.TryAdd(value, path))
            {
                errors.Add(FlowErrors.Body(name.Value,
                    $"节点 {path} 与 {used[value]} 的步骤标识 {value} 重复。"));
                continue;
            }

            ids[path] = new MafStepId(value);
        }

        return ids;
    }
    private static Dictionary<NodePath, MafStepPlan> Plans(
        IReadOnlyList<FlowSemanticNode> executables,
        IReadOnlyDictionary<NodePath, FlowActivationPlan> activations,
        FlowDefinition flow,
        IReadOnlyDictionary<NodePath, MafStepId> ids,
        List<Error> errors)
    {
        Dictionary<NodePath, MafStepPlan> plans = [];
        foreach (FlowSemanticNode executable in executables)
        {
            CheckShape(executable, ids, flow.Name, errors);
            if (!activations.TryGetValue(executable.Path, out FlowActivationPlan? activation))
            {
                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {Label(executable, ids)} 缺少启动计划，编译产物不完整。"));
                continue;
            }

            List<MafInputPlan> inputs = Inputs(activation, flow, ids, errors);
            MafStepId[] upstreams = [.. inputs
                .Select(input => input.UpstreamStep)
                .OfType<MafStepId>()
                .Distinct()];

            plans[executable.Path] = new MafStepPlan(
                inputs,
                upstreams,
                activation.StartsOnStart,
                activation.StartMode == FlowStartMode.External,
                activation.MaxExecutions,
                activation.Emission == NodeEmission.Once ? MafEmission.Once : MafEmission.Repeated);
        }

        return plans;
    }

    private static void CheckShape(
        FlowSemanticNode executable,
        IReadOnlyDictionary<NodePath, MafStepId> ids,
        FlowName name,
        List<Error> errors)
    {
        string label = Label(executable, ids);
        NodeTypeShape? shape = executable.Spec.Type?.Shape;

        if (shape is { DispatchesExecutions: false })
        {
            errors.Add(FlowErrors.Body(name.Value, $"步骤 {label} 的节点类型不派发执行，目标不支持。"));
        }
    }

    /// <summary>容器目标能力：门控、发布上限与多成员输出齐备需要容器发布节点。</summary>
    private static void CheckContainers(
        FlowSemantics compilation,
        FlowName name,
        List<Error> errors)
    {
        foreach ((NodePath path, FlowContainerPlan plan) in compilation.Containers)
        {
            if (plan.Gates.Count > 0)
            {
                errors.Add(FlowErrors.Body(name.Value, $"容器 {path} 的触发门控目标不支持。"));
            }

            if (plan.MaxExecutions != int.MaxValue)
            {
                errors.Add(FlowErrors.Body(name.Value, $"容器 {path} 的发布上限目标不支持。"));
            }

            FlowSemanticNode? container = compilation.Find(path);
            if (container is not null && plan.Members.Count > 1 && container.Spec.Outputs.Count > 0)
            {
                errors.Add(FlowErrors.Body(name.Value, $"容器 {path} 的多成员输出齐备目标不支持。"));
            }
        }
    }

    private static List<MafInputPlan> Inputs(
        FlowActivationPlan activation,
        FlowDefinition flow,
        IReadOnlyDictionary<NodePath, MafStepId> ids,
        List<Error> errors)
    {
        List<MafInputPlan> plans = [];
        string label = Label(activation.Path, ids);

        int order = 0;
        foreach (FlowSemanticInput input in activation.Inputs)
        {
            AddPlan(input, order++, flow, plans, errors, label, ids);
        }

        return plans;
    }

    private static void AddPlan(
            FlowSemanticInput input,
            int order,
            FlowDefinition flow,
            List<MafInputPlan> plans,
            List<Error> errors,
            string label,
            IReadOnlyDictionary<NodePath, MafStepId> ids)
    {
        InputPort port = input.Port;
        FlowSource source = input.Source;
        switch (source.Kind)
        {
            case FlowSourceKind.StartFixed:
            case FlowSourceKind.NodeConstant:
            case FlowSourceKind.Default:
                plans.Add(MafInputPlan.Constant(port, source.Text ?? string.Empty, order));
                return;

            case FlowSourceKind.StartInput:
                plans.Add(MafInputPlan.Start(
                    port,
                    source.Port ?? port.Name,
                    input.Group,
                    ConditionOf(input.Condition),
                    order));
                return;

            case FlowSourceKind.NodeOutput:
                if (source.Node is { } node
                    && source.Port is { } sourcePort
                    && ids.TryGetValue(node, out MafStepId step))
                {
                    plans.Add(MafInputPlan.Upstream(
                        port,
                        step,
                        sourcePort,
                        input.Group,
                        ConditionOf(input.Condition),
                        order));
                    return;
                }

                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {label} 的输入 {port.Name} 来源 {source.Display} 不是执行步骤端口。"));
                return;

            case FlowSourceKind.RuntimeConstant:
                if (source.Node is { } constantNode
                    && source.Port is { } constantPort
                    && ids.TryGetValue(constantNode, out MafStepId constantStep))
                {
                    plans.Add(MafInputPlan.RuntimeConstant(
                        port,
                        constantStep,
                        constantPort,
                        input.Group,
                        ConditionOf(input.Condition),
                        order));
                    return;
                }

                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {label} 的输入 {port.Name} 来源 {source.Display} 不是执行步骤端口。"));
                return;

            case FlowSourceKind.Missing when port.Role == InputRole.Control:
                return;

            default:
                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {label} 的输入 {port.Name} 缺少来源终点，编译产物不完整。"));
                return;
        }
    }

    private static bool NeedsFlowModel(FlowSemanticNode executable, MafStepPlan? plan)
    {
        if (executable.Spec.Type?.ModelPort is not { } modelPort)
        {
            return false;
        }

        if (plan is null)
        {
            return true;
        }

        bool found = false;
        foreach (MafInputPlan input in plan.Inputs.Where(input => input.Port.Name == modelPort))
        {
            found = true;
            if (input.Kind == MafInputKind.StartInput && input.StartPort == MafFlowDefinition.ModelPort)
            {
                return true;
            }
        }

        return !found;
    }

    private static List<MafStartPort> StartPorts(
        FlowDefinition flow,
        bool requiresModel,
        List<Error> errors)
    {
        List<MafStartPort> ports = [];
        foreach (Port port in flow.StartPorts)
        {
            if (port.Name == MafFlowDefinition.ModelPort)
            {
                if (!requiresModel)
                {
                    continue;
                }

                if (port.Value is { Length: > 0 })
                {
                    errors.Add(FlowErrors.Body(flow.Name.Value,
                        $"开始端口 {port.Name} 不能是固定值，流程级模型由提交或当前模型给出。"));
                    continue;
                }

                ports.Add(new MafStartPort(port.Name, port.Default)
                {
                    Kind = KindOf(port.Type),
                    Mode = ModeOf(port.Mode),
                    RequiresInput = true,
                });
                continue;
            }

            if (port.Mode == PortMode.Constant && port.Value is { Length: > 0 })
            {
                continue;
            }

            ports.Add(new MafStartPort(port.Name, port.Default)
            {
                Kind = KindOf(port.Type),
                Mode = ModeOf(port.Mode),
                RequiresInput = PortRules.CarriesContent(port.Type),
            });
        }

        return ports;
    }

    private static string Label(FlowSemanticNode executable, IReadOnlyDictionary<NodePath, MafStepId> ids) =>
        Label(executable.Path, ids);

    private static string Label(NodePath path, IReadOnlyDictionary<NodePath, MafStepId> ids) =>
        ids.TryGetValue(path, out MafStepId id) ? id.Value : path.Value;

    private static ExecutionPortKind KindOf(PortType type) => type.Semantics switch
    {
        PortSemantics.Context => ExecutionPortKind.Context,
        PortSemantics.Signal => ExecutionPortKind.Signal,
        _ => ExecutionPortKind.Text,
    };

    private static MafPortMode ModeOf(PortMode mode) => mode switch
    {
        PortMode.Trigger => MafPortMode.Trigger,
        PortMode.Constant => MafPortMode.Constant,
        _ => MafPortMode.Plain,
    };

    private static MafTriggerCondition ConditionOf(TriggerCondition condition) =>
        condition == TriggerCondition.Negative ? MafTriggerCondition.Negative : MafTriggerCondition.Positive;
}