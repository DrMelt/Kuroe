using Kuroe.Flow.Graph.Shared.StaticGraph;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Flow.Control.Runtime.Nodes;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Flow.Control.Runtime.Graph;

/// <summary>为执行节点装配执行输入：参数端口只进入文本视图，其余输入进入内容与文本视图，可选 Signal 输入只参与启动。
/// <see cref="PortTypes.Context"/> 内容端口置于内容输入最前，其余按组内连接序。
/// 取值按上游发布原样进入，装配层不改变内容长度。</summary>
internal static class GraphExecutionInputBuilder
{
    /// <summary>为执行节点装配这一轮的输入。</summary>
    internal static GraphExecutionInput Build(
        TaskId id,
        RuntimeExecutable node,
        NodeInputValues inputs,
        INodeDeclaration? declaration,
        NodeGraph graph)
    {
        List<InputValue> contextInput = [];
        List<InputValue> values = [];
        Dictionary<PortName, List<ContextValue>> textValues = [];
        Dictionary<PortName, string> texts = [];
        foreach (NodeInputValue input in inputs.Ordered)
        {
            InputPort? declared = node.Executable.FindInput(input.TargetInput);
            if (declared is { Optional: true, Type.Semantics: PortSemantics.Signal })
            {
                continue;
            }

            InputValue value = new(input.TargetInput, input.Value);
            if (declared is not { } port
                || (!PortRules.IsParameterPort(node.Executable.Type, port.Name)
                    && (!port.Optional || port.Type.Semantics == PortSemantics.Text)))
            {
                List<InputValue> target = input.Type.Semantics == PortSemantics.Context ? contextInput : values;
                target.Add(value);
            }

            AddText(textValues, value);
        }

        foreach (InputPort port in node.Executable.Inputs)
        {
            if (inputs.Connected(port.Name))
            {
                continue;
            }

            string? constant = inputs.Text(port.Name);
            if (constant is not null)
            {
                texts[port.Name] = constant;
                if (!port.Optional
                    && !PortRules.IsParameterPort(node.Executable.Type, port.Name))
                {
                    ContextSource origin = StaticInputSources.Of(graph, node.Path, port.Name)
                        ?? new ConstantSource(node.Path, port.Name);
                    InputValue constantValue = new(
                        port.Name,
                        new ContextValue(origin, constant));
                    List<InputValue> target = port.Type.Semantics == PortSemantics.Context ? contextInput : values;
                    target.Add(constantValue);
                }

                continue;
            }

            if (inputs.Connected(port.Name)
                || port.Type != PortTypes.Text
                || port.Default is not { Length: > 0 } text)
            {
                continue;
            }

            InputValue value = new(
                port.Name,
                new ContextValue(new DefaultSource(node.Path, port.Name), text));
            if (!port.Optional
                && !PortRules.IsParameterPort(node.Executable.Type, port.Name))
            {
                values.Add(value);
            }

            AddText(textValues, value);
        }

        // 上下文输入端口的内容与系统指令一起构成请求前缀段，置于取值最前
        values.InsertRange(0, contextInput);

        // 端口文本与取值来自同一份取值，常量端口优先
        foreach ((PortName port, List<ContextValue> list) in textValues)
        {
            if (!texts.ContainsKey(port) && ContextValues.Join(list) is { } text)
            {
                texts[port] = text;
            }
        }

        return new GraphExecutionInput
        {
            Task = id,
            Node = node.Path,
            Instance = node.Progress.Instance,
            Type = node.Executable.Type,
            Declaration = declaration,
            ExecutionCount = node.Executions + 1,
            MaxAttempts = node.Executable.MaxExecutions,
            Inputs = values,
            Texts = texts,
            OutputPorts = node.Executable.SubmittablePorts,
            InputPorts = node.Executable.Inputs,
        };
    }

    /// <summary>记录一条取值的文本，按端口保持到达顺序。</summary>
    private static void AddText(Dictionary<PortName, List<ContextValue>> values, InputValue value)
    {
        if (!values.TryGetValue(value.Port, out List<ContextValue>? list))
        {
            list = [];
            values[value.Port] = list;
        }

        list.Add(value.Value);
    }
}
