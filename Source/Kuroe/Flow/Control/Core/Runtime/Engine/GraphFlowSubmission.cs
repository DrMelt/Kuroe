using Kuroe.Flow.Graph.Contract.StaticGraph;
using ErrorOr;
using Kuroe.Flow.Catalog.Contract;
using Kuroe.Flow.Control.Runtime.Graph;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Record.Contract;
using Kuroe.Flow.Record.Contract;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.TaskModel;

using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using ExecutableNode = Kuroe.Flow.Graph.Contract.StaticGraph.ExecutableNode;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Flow.Control.Runtime.Engine;

/// <summary>图流程的提交与恢复：校验开始输入，建立图状态，从存档重建执行上下文。</summary>
public sealed class GraphFlowSubmission(
    IFlowRuntimeCatalog flows,
    IFlowSnapshotCompiler compiler,
    IHostStartInputs hostStartInputs,
    IHostTaskStart host,
    IExecutionNodeDeclarationResolver declarations,
    ITaskExecutionGateway executions,
    IGraphNodeCapabilities capabilities,
    TimeProvider time,
    IFlowSnapshotSource? snapshots = null) : IFlowSubmission
{
    /// <inheritdoc/>
    public ErrorOr<FlowSubmission> Prepare(TaskId id, FlowName name, StartInputs inputs, string? title)
    {
        ErrorOr<FlowGraph> compiled = flows.FindCompiled(name);
        if (compiled.IsError)
        {
            return compiled.ErrorsOrEmptyList;
        }

        return PrepareCompiled(id, compiled.Value, inputs, title);
    }

    /// <summary>按已编译流程准备提交。</summary>
    public ErrorOr<FlowSubmission> PrepareCompiled(
        TaskId id,
        FlowGraph flow,
        StartInputs inputs,
        string? title)
    {
        NodeGraph graph = flow.Graph;

        // 宿主输入表在提交时解析，流程编译不涉及这份配置
        ErrorOr<IReadOnlyDictionary<PortName, string>> resolved =
            hostStartInputs.Resolve(flow.Definition.Name, HostPorts(flow.Definition.StartPorts));
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        IReadOnlyDictionary<PortName, string> hostInputs = resolved.Value;
        if (CheckInputs(graph.StartPorts, hostInputs, inputs) is { Count: > 0 } inputErrors)
        {
            return inputErrors;
        }

        StartInputs effectiveInputs = FillDefaults(inputs, graph.StartPorts, hostInputs);
        string taskTitle = TaskTitle.Compose(effectiveInputs, flow.Definition.Name, title);

        GraphFlowDefinitionRecord? definition = null;
        if (snapshots is { } snapshotSource)
        {
            ErrorOr<GraphFlowDefinitionRecord> captured = snapshotSource.Capture(flow.Definition.Name);
            if (captured.IsError)
            {
                return captured.ErrorsOrEmptyList;
            }

            definition = captured.Value;
        }

        ErrorOr<IPortTexts> start = host.Prepare(id, hostInputs);
        if (start.IsError)
        {
            return start.ErrorsOrEmptyList;
        }

        if (CheckStartTexts(hostInputs, start.Value) is { Count: > 0 } startErrors)
        {
            return startErrors;
        }

        StartPortValues startPorts = new(graph.StartPorts, start.Value, effectiveInputs);

        // 等待型节点不进入派发路径；派发节点在静态值全部就绪后再要求执行节点声明可解析
        StaticPortValues staticPorts = new(graph, startPorts);
        foreach (InputBinding binding in graph.StartOutgoing)
        {
            if (graph[binding.Target] is not ExecutableNode target
                || graph.ShapeOf(target.Path) is { DispatchesExecutions: false }
                || !staticPorts.FullyResolved(target))
            {
                continue;
            }

            ErrorOr<INodeDeclaration> declaration = declarations.Resolve(target, staticPorts.For(target, InstanceId.Root));
            if (declaration.IsError)
            {
                return declaration.ErrorsOrEmptyList;
            }
        }

        GraphFlowState state = new(flow, effectiveInputs, start.Value, startPorts, definition, executions, capabilities, time);

        return new FlowSubmission(
            state,
            taskTitle,
            new FlowTexts(start.Value.Texts),
            definition);
    }
    /// <inheritdoc/>
    public ErrorOr<FlowRestore> Restore(TaskRecord record)
    {
        if (record.Flow.Definition is not GraphFlowDefinitionRecord definition
            || record.Flow.State is not GraphFlowStateRecord saved)
        {
            return [Error.Failure(FlowErrorCodes.RecordFormat, "存档的流程记录不是图流程。")];
        }

        ErrorOr<FlowGraph> compiled = compiler.Compile(definition);
        if (compiled.IsError)
        {
            return compiled.ErrorsOrEmptyList;
        }

        FlowGraph flow = compiled.Value;
        PortTexts startTexts = new(saved.Start.StartTexts);
        StartPortValues startPorts = new(flow.Graph.StartPorts, startTexts, saved.Start.Inputs);
        GraphFlowState state = new(flow, saved.Start.Inputs, startTexts, startPorts, definition, executions, capabilities, time)
        {
            RestoreNodes = saved.Nodes,
            RestorePorts = saved.Ports,
            Seed = saved.Pending,
            SavedAt = record.SavedAt,
        };

        List<IExecution> units = [];
        Dictionary<ExecutionId, InstanceId> instances = [];
        foreach (GraphExecutionInstanceRecord instance in saved.ExecutionInstances)
        {
            instances.TryAdd(instance.Id, instance.Instance);
        }

        Dictionary<(InstanceId Instance, string Step), int> rounds = [];
        try
        {
            foreach (ExecutionRecord executionRecord in record.Executions)
            {
                NodePath path = GraphRecordSteps.Parse(executionRecord.Step);
                if (flow.Graph[path] is not ExecutableNode node)
                {
                    return [Error.Failure(
                        GraphFlowErrors.RecordFlowMismatch,
                        $"存档执行节点 {path} 不在流程图中。")];
                }

                if (!instances.TryGetValue(executionRecord.Id, out InstanceId? instance))
                {
                    return [Error.Failure(
                        GraphFlowErrors.RecordStepMismatch,
                        $"存档执行 {executionRecord.Id.Value} 缺少实例归属。")];
                }

                int attempt = rounds.GetValueOrDefault((instance, executionRecord.Step.Value)) + 1;
                rounds[(instance, executionRecord.Step.Value)] = attempt;
                GraphExecutionInput input = BuildInput(record.Identity.Id, node, executionRecord, flow.Graph, attempt, instance);
                GraphExecution execution = GraphExecution.Restore(executionRecord, input, executions, capabilities);
                state.Bind(execution.Unit.Id, input, execution.ControlVersion);
                units.Add(execution.Unit);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            return [Error.Failure(GraphFlowErrors.RecordStepMismatch, ex.Message)];
        }

        return new FlowRestore(
            state,
            new FlowTexts(saved.Start.StartTexts),
            units,
            saved.Pending);
    }

    private GraphExecutionInput BuildInput(
        TaskId task,
        ExecutableNode node,
        ExecutionRecord saved,
        NodeGraph graph,
        int attempt,
        InstanceId instance)
    {
        GraphExecutionInput input = new()
        {
            Task = task,
            Node = node.Path,
            Instance = instance,
            Type = node.Type,
            ExecutionCount = attempt,
            MaxAttempts = node.MaxExecutions,
            Inputs =
            [
                .. saved.Inputs.Select(value => new InputValue(
                    new PortName(value.Port.Value),
                    new ContextValue(
                        StaticInputSources.Of(graph, node.Path, new PortName(value.Port.Value))
                            ?? GraphRecordSources.Read(value.Source),
                        value.Text))),
            ],
            OutputPorts = node.SubmittablePorts,
            Rules = OutputRuleMapping.ToExecutionRules(node.Spec.OutputValidation),
        };

        if (declarations.Resolve(node, input) is { IsError: false } declaration)
        {
            input = input with { Declaration = declaration.Value };
        }

        return input;
    }
    /// <summary>宿主开始输入解析使用的开始端口：名称、固定值与是否承载文本。</summary>
    private static IReadOnlyList<HostStartPort> HostPorts(IReadOnlyList<Port> ports) =>
        [.. ports.Select(port => new HostStartPort(port.Name, port.Value, PortRules.CarriesText(port.Type)))];

    /// <summary>开始输入必须覆盖承载内容、不带固定值、不带默认值且未绑定宿主输入的开始端口，且只落在用户端口上。</summary>
    private static List<Error> CheckInputs(
        IReadOnlyList<Port> ports,
        IReadOnlyDictionary<PortName, string> hostInputs,
        StartInputs inputs)
    {
        List<PortName> required =
        [
            .. ports
                .Where(port => StartInputRules.RequiresInput(port, hostInputs.ContainsKey(port.Name)))
                .Select(port => port.Name),
        ];

        List<StartInput> supplied = [.. inputs.Values.DistinctBy(input => input.Port)];

        return
        [
            .. required.Where(port => inputs.Text(port) is null).Select(MissingInput),
            .. ports
                .Where(port => StartInputRules.AcceptsInput(port, hostInputs.ContainsKey(port.Name))
                    && inputs.Text(port.Name) is { } text
                    && string.IsNullOrWhiteSpace(text))
                .Select(port => BlankInput(port.Name)),
            .. inputs.Values
                .GroupBy(input => input.Port)
                .Where(group => group.Count() > 1)
                .Select(group => DuplicateInput(group.Key)),
            .. supplied
                .Where(input => ports.Find(input.Port) is null)
                .Select(input => UnknownInput(input.Port)),
            .. supplied
                .Where(input => KindOf(input.Port) == StartInputKind.Host)
                .Select(input => HostInput(input.Port)),
            .. supplied
                .Where(input => KindOf(input.Port) == StartInputKind.Fixed)
                .Select(input => ConstantInput(input.Port)),
            .. supplied
                .Where(input => KindOf(input.Port) == StartInputKind.Automatic)
                .Select(input => NonContentInput(input.Port)),
        ];

        StartInputKind? KindOf(PortName port) => ports.Find(port) is { } declared
            ? StartInputRules.Kind(declared, hostInputs.ContainsKey(port))
            : null;
    }

    /// <summary>把省略的默认值端口补进开始输入，已提交的值保持不变。</summary>
    private static StartInputs FillDefaults(
        StartInputs inputs,
        IReadOnlyList<Port> ports,
        IReadOnlyDictionary<PortName, string> hostInputs)
    {
        List<StartInput> values = [.. inputs.Values];
        foreach (Port port in ports)
        {
            if (StartInputRules.AcceptsInput(port, hostInputs.ContainsKey(port.Name))
                && port.Default is { Length: > 0 } defaultValue
                && inputs.Text(port.Name) is null)
            {
                values.Add(new StartInput(port.Name, defaultValue));
            }
        }

        return values.Count == inputs.Values.Count ? inputs : new StartInputs(values);
    }

    /// <summary>宿主必须为每个绑定端口给出非空值。</summary>
    private static List<Error> CheckStartTexts(
        IReadOnlyDictionary<PortName, string> hostInputs,
        IPortTexts values)
    {
        List<Error> errors = [];
        foreach (PortName port in hostInputs.Keys)
        {
            string? text = values.Text(port);
            if (text is null)
            {
                errors.Add(MissingHostValue(port));
            }
            else if (string.IsNullOrWhiteSpace(text))
            {
                errors.Add(BlankHostValue(port));
            }
        }

        return errors;
    }
    private static Error MissingInput(PortName port) =>
            Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 没有输入。");

    private static Error BlankInput(PortName port) =>
        Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 的输入不能为空。");

    private static Error UnknownInput(PortName port) =>
        Error.Validation(FlowErrorCodes.TaskInput, $"流程没有开始端口 {port}。");

    private static Error ConstantInput(PortName port) =>
        Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 带固定值，不接受提交输入。");

    private static Error HostInput(PortName port) =>
        Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 由宿主提供，不接受提交输入。");

    private static Error NonContentInput(PortName port) =>
        Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 不承载内容，不接受提交输入。");

    private static Error MissingHostValue(PortName port) =>
        Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 的宿主输入没有给出值。");

    private static Error BlankHostValue(PortName port) =>
        Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 的宿主输入不能为空。");

    private static Error DuplicateInput(PortName port) =>
        Error.Validation(FlowErrorCodes.TaskInput, $"开始端口 {port} 的输入重复。");
}