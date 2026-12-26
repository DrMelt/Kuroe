using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Flow.Control.Runtime.Node;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Control.Runtime.Graph;

/// <summary>为执行节点装配执行输入：除可选 Signal 外，输入进入统一输入取值。
/// <see cref="PortTypes.Context"/> 内容端口置于输入最前，其余按组内连接序。
/// 取值按上游发布原样进入，装配层不改变内容长度。输出校验规则取执行节点声明的规则表。</summary>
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
        foreach (NodeInputValue input in inputs.Ordered)
        {
            InputPort? declared = node.Executable.FindInput(input.TargetInput);
            if (declared is { Optional: true, Type.Semantics: PortSemantics.Signal })
            {
                continue;
            }

            InputValue value = new(input.TargetInput, input.Value);
            List<InputValue> target = input.Type.Semantics == PortSemantics.Context ? contextInput : values;
            target.Add(value);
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
                if (port.Type.Semantics != PortSemantics.Signal)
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

            if (port.Type.Semantics != PortSemantics.Text
                || port.Default is not { Length: > 0 } text)
            {
                continue;
            }

            values.Add(new InputValue(
                port.Name,
                new ContextValue(new DefaultSource(node.Path, port.Name), text)));
        }

        // 上下文输入端口的内容与系统指令一起构成请求前缀段，置于取值最前
        values.InsertRange(0, contextInput);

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
            OutputPorts = node.Executable.SubmittablePorts,
            InputPorts = node.Executable.Inputs,
            Rules = OutputRuleMapping.ToExecutionRules(node.Executable.Spec.OutputValidation),
        };
    }
}
