using System.Security.Cryptography;
using System.Text;
using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Semantics.Contract;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Maf.Compilation.Contract;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Compilation.Projection;

/// <summary>单条流程的 MAF 投影：从语言解析结果建立步骤、输入计划与连接，保留目标结构诊断。</summary>
internal static class MafFlowProjection
{
    /// <summary>把语言解析完成的流程投影为 MAF 流程定义。</summary>
    internal static ErrorOr<MafFlowDefinition> Project(
        FlowSemantics compilation,
        IMafNodeExecutions executions)
    {
        FlowDefinition flow = compilation.Definition;
        List<Error> errors = [];
        List<FlowSemanticNode> executables = [.. compilation.Executables];
        List<FlowSemanticNode> containers =
        [
            .. compilation.Containers.Keys
                .Select(path => compilation.Find(path))
                .OfType<FlowSemanticNode>(),
        ];

        if (executables.Count == 0)
        {
            return [FlowErrors.Body(flow.Name.Value, "流程没有执行节点，无法装配成 MAF 步骤。")];
        }

        Dictionary<NodePath, MafNodeId> ids = NodeIds(executables, containers, flow.Name, errors);
        Dictionary<NodePath, MafContainer> containerNodes =
            Containers(compilation, containers, ids, flow.Name, errors);
        Dictionary<NodePath, MafStepPlan> plans =
            Plans(executables, compilation, flow, ids, containerNodes, errors);
        HashSet<NodePath> flowModelSteps =
        [
            .. executables
                .Where(executable => NeedsFlowModel(executable, plans.GetValueOrDefault(executable.Path)))
                .Select(executable => executable.Path),
        ];
        IReadOnlyList<MafStartPort> startPorts = StartPorts(flow, flowModelSteps.Count > 0, errors);

        List<MafStep> steps = [];
        HashSet<MafEdge> edges = [];
        foreach (FlowSemanticNode executable in executables)
        {
            if (!ids.TryGetValue(executable.Path, out MafNodeId id)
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
            ErrorOr<ExecutionRuleTable?> rules = MafOutputRuleMapping.ToExecutionRules(
                executable.Spec.Spec?.OutputValidation,
                flow.Name.Value);
            if (rules.IsError)
            {
                errors.AddRange(rules.ErrorsOrEmptyList);
                continue;
            }

            MafInstanceBoundary? instance = MemberScope(executable.Path, containerNodes);
            steps.Add(new MafStep(
                id,
                executable.Spec.Label.Value,
                [.. PortRules.RequiringSubmission(outputs, emission).Select(port => port.Name)],
                new MafStepInvocation(binder),
                new MafStepInputAssembler(plan.Inputs))
            {
                Kind = type.Kind.Value,
                InputPorts = plan.DeclaredInputs,
                Attributes =
                [
                    .. type.Attributes.Select(attribute => new MafNodeAttributeEntry(attribute.Name, attribute.Value)),
                ],
                Path = PathOf(executable.Path),
                InstanceBoundary = instance,
                ModelPort = type.ModelPort,
                ModelSource = plan.ModelSource,
                NeedsFlowModel = flowModelSteps.Contains(executable.Path),
                StartsOnStart = plan.StartsOnStart,
                ExternalStart = plan.ExternalStart,
                MaxExecutions = plan.MaxExecutions,
                Emission = plan.Emission,
                Rules = rules.Value,
                OutputPlan =
                [
                    .. outputs.Select(port =>
                    {
                        NodeOutputOrigin origin = executable.FindOutput(port.Name)?.Origin
                            ?? NodeOutputOrigin.Contract;

                        return new MafOutputPort(
                            port.Name,
                            KindOf(port.Type),
                            port.Trigger,
                            origin == NodeOutputOrigin.Contract
                                && PortRules.RequiresSubmission(port, emission))
                        {
                            Origin = origin == NodeOutputOrigin.Contract
                                ? ExecutionOutputOrigin.Contract
                                : ExecutionOutputOrigin.Executor,
                            Constant = port.IsConstant,
                            Value = port.Value,
                            Description = port.Description,
                            TypeName = port.Type.Name,
                        };
                    }),
                ],
            });

            foreach (MafNodeId upstream in plan.Upstreams)
            {
                edges.Add(new MafEdge(upstream, id));
            }
        }

        foreach (MafContainer container in containerNodes.Values)
        {
            foreach (MafNodeId member in container.Members)
            {
                edges.Add(new MafEdge(member, container.Id));
            }

            foreach (MafNodeId upstream in container.Upstreams)
            {
                edges.Add(new MafEdge(upstream, container.Id));
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        MafFlowDefinition definition = new(flow.Name, startPorts, steps, [.. edges])
        {
            Description = flow.Description,
            Containers = [.. containerNodes.Values],
        };

        if (definition.Validate() is { Count: > 0 } invalid)
        {
            return [.. invalid];
        }

        return definition with
        {
            Fingerprint = Fingerprint(definition),
        };
    }

    private static string Fingerprint(MafFlowDefinition flow)
    {
        StringBuilder text = new();
        void Line(params object?[] values) =>
            text.AppendJoin('\u001f', values).Append('\n');
        void Expression(ExecutionExpression expression)
        {
            switch (expression)
            {
                case ExecutionExpression.All all:
                    Operands("all", all.Operands);
                    break;

                case ExecutionExpression.Any any:
                    Operands("any", any.Operands);
                    break;

                case ExecutionExpression.Negation not:
                    Line("not");
                    Expression(not.Operand);
                    break;

                case ExecutionExpression.Port port:
                    Line("port", port.Name.Value, port.State);
                    break;

                case ExecutionExpression.Count count:
                    Line("count", count.Comparison, count.Value);
                    Operands("count-operands", count.Operands);
                    break;

                default:
                    Line("expression", expression.GetType().Name);
                    break;
            }
        }

        void Operands(string kind, IReadOnlyList<ExecutionExpression> operands)
        {
            Line(kind, operands.Count);
            foreach (ExecutionExpression operand in operands)
            {
                Expression(operand);
            }
        }

        Line("flow", flow.Name.Value, flow.Description);
        foreach (MafStartPort port in flow.StartPorts)
        {
            Line(
                "start",
                port.Name.Value,
                port.Kind,
                port.Mode,
                port.RequiresInput,
                port.Default,
                port.Value,
                port.TypeName,
                port.Description);
        }

        foreach (MafStep step in flow.Steps)
        {
            Line(
                "step",
                step.Id.Value,
                step.Label,
                step.Path.Value,
                step.Kind,
                step.ModelPort?.Value,
                step.ModelSource,
                step.NeedsFlowModel,
                step.StartsOnStart,
                step.ExternalStart,
                step.MaxExecutions,
                step.Emission);
            foreach (MafInputPort input in step.InputPorts)
            {
                Line(
                    "input",
                    input.Name.Value,
                    input.Kind,
                    input.Required,
                    input.Static,
                    input.Trigger,
                    input.DefaultText,
                    input.Source,
                    input.Description,
                    input.TypeName);
            }

            foreach (MafOutputPort output in step.OutputPorts())
            {
                Line(
                    "output",
                    output.Name.Value,
                    output.Kind,
                    output.Trigger,
                    output.Required,
                    output.Constant,
                    output.Value,
                    output.Description,
                    output.TypeName);
            }

            if (step.Rules is { } rules)
            {
                foreach (ExecutionRule rule in rules.Rules)
                {
                    Line("rule", rule.Name.Value, rule.Message);
                    Expression(rule.Expression);
                }
            }

            foreach (MafNodeAttributeEntry attribute in step.Attributes)
            {
                Line("attribute", attribute.Name, attribute.Value);
            }
        }

        foreach (MafContainer container in flow.Containers)
        {
            Line(
                "container",
                container.Id.Value,
                container.Label,
                container.Path.Value,
                container.TypeName,
                container.MaxExecutions,
                container.Outputs.Count);
            foreach (MafInputPort input in container.Inputs)
            {
                Line(
                    "container-input",
                    input.Name.Value,
                    input.Kind,
                    input.Required,
                    input.Static,
                    input.Trigger,
                    input.DefaultText,
                    input.Source,
                    input.Description,
                    input.TypeName);
            }

            foreach (MafNodeId member in container.Members)
            {
                Line("member", member.Value);
            }

            foreach (MafContainerGate gate in container.Gates)
            {
                Line(
                    "gate",
                    gate.Port.Value,
                    gate.StartPort?.Value,
                    gate.UpstreamNode?.Value,
                    gate.UpstreamPort?.Value,
                    gate.CarriesTrigger,
                    gate.Condition,
                    gate.Kind);
            }

            foreach (MafContainerOutput output in container.Outputs)
            {
                Line(
                    "container-output",
                    output.Port.Value,
                    output.Kind,
                    output.Trigger,
                    output.Constant,
                    output.SourceNode?.Value,
                    output.SourcePort?.Value,
                    output.Value,
                    output.Description,
                    output.TypeName);
            }

            if (container.PublishTrigger is { } trigger)
            {
                Line(
                    "container-publish-trigger",
                    trigger.SourceNode.Value,
                    trigger.SourcePort.Value,
                    trigger.Kind);
            }
        }

        foreach (MafEdge edge in flow.Edges
            .OrderBy(edge => edge.From.Value, StringComparer.Ordinal)
            .ThenBy(edge => edge.To.Value, StringComparer.Ordinal))
        {
            Line("edge", edge.From.Value, edge.To.Value);
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static Dictionary<NodePath, MafNodeId> NodeIds(
        IReadOnlyList<FlowSemanticNode> executables,
        IReadOnlyList<FlowSemanticNode> containers,
        FlowName name,
        List<Error> errors)
    {
        Dictionary<NodePath, MafNodeId> ids = [];
        Dictionary<string, NodePath> used = [];
        foreach (NodePath path in executables.Concat(containers).Select(node => node.Path))
        {
            MafNodeId id = MafNodeId.FromPath(PathOf(path));
            if (!used.TryAdd(id.Value, path))
            {
                errors.Add(FlowErrors.Body(name.Value,
                    $"节点 {path} 与 {used[id.Value]} 的节点标识 {id.Value} 重复。"));
                continue;
            }

            ids[path] = id;
        }

        return ids;
    }

    private static MafPath PathOf(NodePath path) =>
        new([.. path.Levels.Select(level => level.Value)]);
    private static Dictionary<NodePath, MafStepPlan> Plans(
        IReadOnlyList<FlowSemanticNode> executables,
        FlowSemantics compilation,
        FlowDefinition flow,
        IReadOnlyDictionary<NodePath, MafNodeId> ids,
        IReadOnlyDictionary<NodePath, MafContainer> containers,
        List<Error> errors)
    {
        Dictionary<NodePath, MafStepPlan> plans = [];
        foreach (FlowSemanticNode executable in executables)
        {
            CheckShape(executable, ids, flow.Name, errors);
            if (!compilation.Activations.TryGetValue(executable.Path, out FlowActivationPlan? activation))
            {
                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {Label(executable, ids)} 缺少启动计划，编译产物不完整。"));
                continue;
            }

            List<MafInputPlan> inputs = Inputs(activation, compilation, flow, ids, containers, errors);
            MafNodeId[] upstreams = [.. inputs
                .Select(input => input.UpstreamNode)
                .OfType<MafNodeId>()
                .Distinct()];
            IReadOnlyList<MafInputPort> declaredInputs = DeclaredInputs(executable, activation);
            string? modelSource = ModelSource(executable, activation);

            plans[executable.Path] = new MafStepPlan(
                inputs,
                declaredInputs,
                upstreams,
                activation.StartsOnStart,
                activation.StartMode == FlowStartMode.External,
                activation.MaxExecutions,
                activation.Emission == NodeEmission.Once ? MafEmission.Once : MafEmission.Repeated,
                modelSource);
        }

        return plans;
    }

    private static void CheckShape(
        FlowSemanticNode executable,
        IReadOnlyDictionary<NodePath, MafNodeId> ids,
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

    /// <summary>步骤所属容器与实例边界。</summary>
    private static MafInstanceBoundary? MemberScope(
        NodePath path,
        Dictionary<NodePath, MafContainer> containers)
    {
        if (path.Parent is not { } parentPath || !containers.TryGetValue(parentPath, out MafContainer? parent))
        {
            return null;
        }

        (MafNodeId Source, PortName Port)? gate = FindGate(parentPath, containers);
        return new MafInstanceBoundary(
            parent.Id,
            parent.Id,
            gate?.Source,
            gate?.Port,
            parentPath.Depth == 1,
            parentPath.Depth == 1);
    }

    /// <summary>容器自身的实例边界。</summary>
    private static MafInstanceBoundary? ContainerScope(
        NodePath path,
        Dictionary<NodePath, MafContainer> containers)
    {
        if (path.Parent is not { } parentPath || !containers.TryGetValue(parentPath, out MafContainer? parent))
        {
            return null;
        }

        MafContainer self = containers[path];
        (MafNodeId Source, PortName Port)? gate = FindGate(path, containers);
        return new MafInstanceBoundary(
            parent.Id,
            self.Id,
            gate?.Source,
            gate?.Port,
            parentPath.Depth == 1,
            false);
    }

    /// <summary>沿容器层级取最近的 Trigger 门控来源与端口。</summary>
    private static (MafNodeId Source, PortName Port)? FindGate(
        NodePath path,
        Dictionary<NodePath, MafContainer> containers)
    {
        for (NodePath? current = path; current is { } candidate; current = candidate.Parent)
        {
            if (!containers.TryGetValue(candidate, out MafContainer? container))
            {
                continue;
            }

            MafContainerGate? gate = container.Gates.FirstOrDefault(item =>
                item.CarriesTrigger
                && item.StartPort is null
                && item.UpstreamNode is not null
                && item.UpstreamPort is not null);
            if (gate is { UpstreamNode: { } source, UpstreamPort: { } port })
            {
                return (source, port);
            }
        }

        return null;
    }

    /// <summary>把容器计划投影为发布节点：直接成员、门控、发布触发、动态输出与常量输出。</summary>
    private static Dictionary<NodePath, MafContainer> Containers(
        FlowSemantics compilation,
        IReadOnlyList<FlowSemanticNode> containers,
        Dictionary<NodePath, MafNodeId> ids,
        FlowName name,
        List<Error> errors)
    {
        Dictionary<NodePath, MafContainer> result = [];
        foreach (FlowSemanticNode container in containers)
        {
            if (!ids.TryGetValue(container.Path, out MafNodeId id))
            {
                continue;
            }

            if (!compilation.Containers.TryGetValue(container.Path, out FlowContainerPlan? plan))
            {
                errors.Add(FlowErrors.Body(name.Value,
                    $"容器 {container.Path} 缺少发布计划，编译产物不完整。"));
                continue;
            }

            List<MafNodeId> members = [];
            foreach (NodePath memberPath in plan.Members)
            {
                if (ids.TryGetValue(memberPath, out MafNodeId member))
                {
                    members.Add(member);
                    continue;
                }

                errors.Add(FlowErrors.Body(name.Value,
                    $"容器 {container.Path} 的成员 {memberPath} 不是目标节点。"));
            }

            List<MafContainerGate> gates = [];
            foreach (FlowSemanticInput gate in plan.Gates)
            {
                if (Gate(gate, ids, name, errors) is { } value)
                {
                    gates.Add(value);
                }
            }

            List<MafContainerOutput> outputs = [];
            foreach (Port port in container.Spec.Outputs)
            {
                FlowSemanticOutput? output = container.FindOutput(port.Name);
                bool constant = port.IsConstant;
                MafNodeId? sourceNode = null;
                PortName? sourcePort = null;
                bool hasSource = output?.Binding is not null;
                if (hasSource && !OutputSource(output, ids, container.Path, port.Name, name, errors, out sourceNode, out sourcePort))
                {
                    continue;
                }

                if (!constant && !hasSource)
                {
                    errors.Add(FlowErrors.Body(name.Value,
                        $"容器 {container.Path} 的动态输出 {port.Name} 没有可装配的来源。"));
                    continue;
                }

                outputs.Add(new MafContainerOutput(
                    port.Name,
                    KindOf(port.Type),
                    port.Trigger,
                    constant,
                    sourceNode,
                    sourcePort)
                {
                    Value = port.Value,
                    Description = port.Description,
                    TypeName = port.Type.Name,
                });
            }

            MafContainerTrigger? publishTrigger = null;
            if (plan.PublishTrigger is { } trigger)
            {
                if (trigger.Binding.Node is { } triggerNode
                    && ids.TryGetValue(triggerNode, out MafNodeId triggerId))
                {
                    publishTrigger = new MafContainerTrigger(
                        triggerId,
                        trigger.Binding.Port,
                        KindOf(trigger.Port.Type));
                }
                else
                {
                    errors.Add(FlowErrors.Body(name.Value,
                        $"容器 {container.Path} 的发布触发来源 {trigger.Binding.Display} 不是目标节点。"));
                }
            }

            IReadOnlyList<MafInputPort> inputs =
            [
                .. container.Spec.DeclaredInputs.Select(port => InputMetadata(
                    port,
                    container.Inputs.Where(input => input.Port.Name == port.Name),
                    container: true)),
            ];

            result[container.Path] = new MafContainer(
                id,
                container.Spec.Label.Value,
                members,
                gates,
                outputs)
            {
                Path = PathOf(container.Path),
                Inputs = inputs,
                MaxExecutions = plan.MaxExecutions,
                PublishTrigger = publishTrigger,
                TypeName = container.Spec.Type?.Kind.Value ?? "Container",
            };
        }

        foreach ((NodePath path, MafContainer container) in result.ToArray())
        {
            result[path] = container with
            {
                InstanceBoundary = ContainerScope(path, result),
            };
        }

        return result;
    }

    /// <summary>容器的输出源取声明的成员输出端口，来源由发布配置解析。</summary>
    private static bool OutputSource(
        FlowSemanticOutput? output,
        Dictionary<NodePath, MafNodeId> ids,
        NodePath container,
        PortName port,
        FlowName name,
        List<Error> errors,
        out MafNodeId? sourceNode,
        out PortName? sourcePort)
    {
        sourceNode = null;
        sourcePort = null;
        if (output?.Binding is { Node: { } path, Port: { } value }
            && ids.TryGetValue(path, out MafNodeId id))
        {
            sourceNode = id;
            sourcePort = value;

            return true;
        }

        errors.Add(FlowErrors.Body(name.Value,
            $"容器 {container} 的输出 {port} 没有可装配的来源。"));

        return false;
    }

    /// <summary>门控取值来自开始端口或上游节点；门控自身只抑制发布，不驱动发布。</summary>
    private static MafContainerGate? Gate(
        FlowSemanticInput gate,
        Dictionary<NodePath, MafNodeId> ids,
        FlowName name,
        List<Error> errors)
    {
        MafTriggerCondition condition = ConditionOf(gate.Condition);
        if (gate.Binding is { IsStart: true } start)
        {
            return new MafContainerGate(
                gate.Port.Name,
                start.Port,
                null,
                null,
                true,
                condition)
            {
                Kind = KindOf(gate.Port.Type),
            };
        }

        if (gate.Binding is null && gate.Source.Kind == FlowSourceKind.StartInput)
        {
            return new MafContainerGate(
                gate.Port.Name,
                gate.Source.Port ?? gate.Port.Name,
                null,
                null,
                true,
                condition)
            {
                Kind = KindOf(gate.Port.Type),
            };
        }

        NodePath? node = gate.Binding?.Node ?? gate.Source.Node;
        PortName? port = gate.Binding?.Port ?? gate.Source.Port;
        if (node is { } path && port is { } value && ids.TryGetValue(path, out MafNodeId id))
        {
            return new MafContainerGate(
                gate.Port.Name,
                null,
                id,
                value,
                true,
                condition)
            {
                Kind = KindOf(gate.Port.Type),
            };
        }

        errors.Add(FlowErrors.Body(name.Value,
            $"容器门控 {gate.Port.Name} 的来源 {gate.Source.Display} 不是目标节点。"));

        return null;
    }

    private static List<MafInputPlan> Inputs(
        FlowActivationPlan activation,
        FlowSemantics compilation,
        FlowDefinition flow,
        IReadOnlyDictionary<NodePath, MafNodeId> ids,
        IReadOnlyDictionary<NodePath, MafContainer> containers,
        List<Error> errors)
    {
        List<MafInputPlan> plans = [];
        string label = Label(activation.Path, ids);

        int order = 0;
        foreach (FlowSemanticInput input in activation.Inputs)
        {
            AddPlan(input, order++, compilation, flow, plans, errors, label, ids, containers);
        }

        return plans;
    }

    private static void AddPlan(
            FlowSemanticInput input,
            int order,
            FlowSemantics compilation,
            FlowDefinition flow,
            List<MafInputPlan> plans,
            List<Error> errors,
            string label,
            IReadOnlyDictionary<NodePath, MafNodeId> ids,
            IReadOnlyDictionary<NodePath, MafContainer> containers)
    {
        InputPort port = input.Port;
        FlowSource source = input.Source;
        void Add(MafInputPlan plan) => plans.Add(plan);
        switch (source.Kind)
        {
            case FlowSourceKind.StartFixed:
            case FlowSourceKind.NodeConstant:
            case FlowSourceKind.Default:
                Add(MafInputPlan.Constant(port, source.Text ?? string.Empty, order));
                return;

            case FlowSourceKind.StartInput:
                PortName startPort = source.Port ?? port.Name;
                Add(MafInputPlan.Start(
                    port,
                    startPort,
                    flow.StartPorts.Find(startPort)?.Value,
                    input.Group,
                    ConditionOf(input.Condition),
                    order));
                return;

            case FlowSourceKind.NodeOutput:
                if (input.Binding is { Node: { } bindingNode, Port: { } bindingPort }
                    && containers.TryGetValue(bindingNode, out MafContainer? container)
                    && container.DynamicOutputs.Any(output => output.Port == bindingPort))
                {
                    Add(MafInputPlan.Upstream(
                        port,
                        container.Id,
                        bindingPort,
                        input.Group,
                        ConditionOf(input.Condition),
                        order));
                    return;
                }

                if (source.Node is { } node
                    && source.Port is { } sourcePort
                    && ids.TryGetValue(node, out MafNodeId step))
                {
                    Add(MafInputPlan.Upstream(
                        port,
                        step,
                        sourcePort,
                        input.Group,
                        ConditionOf(input.Condition),
                        order));
                    return;
                }

                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {label} 的输入 {port.Name} 来源 {source.Display} 不是目标节点端口。"));
                return;

            case FlowSourceKind.RuntimeConstant:
                if (source.Node is { } constantNode
                    && source.Port is { } constantPort
                    && ids.TryGetValue(constantNode, out MafNodeId constantStep))
                {
                    Add(MafInputPlan.RuntimeConstant(
                        port,
                        constantStep,
                        constantPort,
                        input.Group,
                        ConditionOf(input.Condition),
                        order));
                    return;
                }

                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {label} 的输入 {port.Name} 来源 {source.Display} 不是目标节点端口。"));
                return;

            case FlowSourceKind.Forwarded:
                if (source.Node is { } containerPath
                    && source.Port is { } boundaryPort
                    && compilation.Find(containerPath) is { } containerNode
                    && containerNode.Inputs.FirstOrDefault(candidate => candidate.Port.Name == boundaryPort) is { } boundary
                    && boundary.Source.Kind != FlowSourceKind.Missing)
                {
                    AddPlan(
                        new FlowSemanticInput(port, -1, TriggerCondition.Positive, boundary.Binding, boundary.Source),
                        order,
                        compilation,
                        flow,
                        plans,
                        errors,
                        label,
                        ids,
                        containers);
                    return;
                }

                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {label} 的输入 {port.Name} 来源 {source.Display} 没有可装配的容器传入来源。"));
                return;

            case FlowSourceKind.Missing when port.Optional:
                return;

            default:
                errors.Add(FlowErrors.Body(flow.Name.Value,
                    $"步骤 {label} 的输入 {port.Name} 缺少来源终点，编译产物不完整。"));
                return;
        }
    }

    private static IReadOnlyList<MafInputPort> DeclaredInputs(
        FlowSemanticNode executable,
        FlowActivationPlan activation) =>
        [
            .. executable.Spec.DeclaredInputs.Select(port => InputMetadata(
                port,
                activation.Inputs.Where(input => input.Port.Name == port.Name),
                container: false)),
        ];

    private static MafInputPort InputMetadata(
        InputPort port,
        IEnumerable<FlowSemanticInput> inputs,
        bool container)
    {
        string source = string.Join(
            "、",
            inputs.Select(SourceLabel).OfType<string>().Distinct());

        IReadOnlyList<FlowSemanticInput> candidates = [.. inputs];
        bool bound = candidates.Any(input => input.IsBound);

        return new MafInputPort(
            port.Name,
            KindOf(port.Type),
            !container && !port.Optional,
            bound,
            port.Optional,
            port.Default,
            source.Length == 0 ? null : source,
            port.Description)
        {
            TypeName = port.Type.Name,
        };
    }

    private static string? ModelSource(FlowSemanticNode executable, FlowActivationPlan activation)
    {
        if (executable.Spec.Type?.ModelPort is not { } modelPort)
        {
            return null;
        }

        FlowSemanticInput? input = activation.Inputs.FirstOrDefault(candidate =>
            candidate.Port.Name == modelPort);

        return input is null ? null : SourceLabel(input);
    }

    private static string? SourceLabel(FlowSemanticInput input)
    {
        if (input.Binding is { } binding)
        {
            return binding.Display;
        }

        return input.Source.IsMissing ? null : input.Source.Display;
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
            bool fixedValue = port.Value is { Length: > 0 };
            bool flowModelPort = requiresModel && port.Name == MafFlowDefinition.ModelPort;
            if (flowModelPort)
            {
                if (fixedValue)
                {
                    errors.Add(FlowErrors.Body(flow.Name.Value,
                        $"开始端口 {port.Name} 不能是固定值，流程级模型由提交或当前模型给出。"));
                    continue;
                }

                ports.Add(new MafStartPort(port.Name, port.Default)
                {
                    Kind = KindOf(port.Type),
                    TypeName = port.Type.Name,
                    Description = port.Description,
                    Mode = ModeOf(port.Mode),
                    RequiresInput = true,
                });
                continue;
            }

            if (fixedValue)
            {
                ports.Add(new MafStartPort(port.Name)
                {
                    Kind = KindOf(port.Type),
                    TypeName = port.Type.Name,
                    Description = port.Description,
                    Mode = ModeOf(port.Mode),
                    RequiresInput = false,
                    Value = port.Value,
                });
                continue;
            }

            ports.Add(new MafStartPort(port.Name, port.Default)
            {
                Kind = KindOf(port.Type),
                TypeName = port.Type.Name,
                Description = port.Description,
                Mode = ModeOf(port.Mode),
                RequiresInput = PortRules.RequiresValue(port.Type),
            });
        }

        return ports;
    }

    private static string Label(FlowSemanticNode executable, IReadOnlyDictionary<NodePath, MafNodeId> ids) =>
        Label(executable.Path, ids);

    private static string Label(NodePath path, IReadOnlyDictionary<NodePath, MafNodeId> ids) =>
        ids.TryGetValue(path, out MafNodeId id) ? id.Value : path.Value;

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