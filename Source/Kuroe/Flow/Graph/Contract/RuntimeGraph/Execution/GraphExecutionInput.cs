using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;

/// <summary>一次图执行的输入：节点身份、轮次、本轮各输入端口取到的内容、执行可读的端口文本与节点声明。
/// 启动的执行只用这里声明的内容，不继承任何未声明的历史。输入端口文本统一经 <see cref="Texts"/> 读取。</summary>
public sealed record GraphExecutionInput : IPortTexts
{
    /// <summary>所属任务。</summary>
    public required TaskId Task { get; init; }

    /// <summary>所属执行节点的路径。</summary>
    public required NodePath Node { get; init; }

    /// <summary>本次执行所属的实例标识。</summary>
    public InstanceId Instance { get; init; } = InstanceId.Root;

    /// <summary>本节点的类型描述，类型专属声明的取用口由类型自己给出。</summary>
    public required INodeType Type { get; init; }

    /// <summary>宿主对该执行节点的声明，引擎透传，未声明时为空。</summary>
    public INodeDeclaration? Declaration { get; init; }

    /// <summary>当前节点已启动的执行数，含本次，从 1 起。</summary>
    public int ExecutionCount { get; init; } = 1;

    /// <summary>该节点的执行轮次上限。</summary>
    public int MaxAttempts { get; init; } = ExecutableSpec.DefaultMaxExecutions;

    /// <summary>本轮各输入端口取到的内容：<see cref="PortTypes.Context"/> 输入端口的取值在最前，其余按生效组内连接序，
    /// 未连接的默认值按输入声明序追加，信号输入不取内容。文本经 <see cref="Text"/> 读取。</summary>
    public IReadOnlyList<InputValue> Inputs { get; init; } = [];

    /// <summary>本轮输入端口的文本视图，按输入取值汇总。</summary>
    public IReadOnlyDictionary<PortName, string> Texts =>
        Inputs
            .GroupBy(value => value.Port)
            .Select(group => (Port: group.Key, Text: ContextValues.Join(group.Select(value => value.Value))))
            .Where(entry => entry.Text is not null)
            .ToDictionary(entry => entry.Port, entry => entry.Text!);

    /// <summary>某个输入端口的文本，多个取值按到达顺序以空行连接，未装配时为空。</summary>
    public string? Text(PortName port) => Texts.GetValueOrDefault(port);

    /// <summary>节点声明的输出端口，未声明时为空。</summary>
    public IReadOnlyList<Port> OutputPorts { get; init; } = [];

    /// <summary>节点声明的输入端口，未声明时为空。</summary>
    public IReadOnlyList<InputPort> InputPorts { get; init; } = [];

    /// <summary>本轮需交回的命名端口：动态 <see cref="PortTypes.Text"/> 与 <see cref="PortTypes.Signal"/> 端口，以及全部运行期常量端口，未声明时为空。</summary>
    public IReadOnlyList<Port> RequiredPorts => PortRules.RequiredFromSubmittable(OutputPorts);

    /// <summary>本次执行遵守的输出校验规则表，未声明规则时为空。
    /// 规则只引用可交回输出端口，由定义层校验给定，执行请求原样携带。</summary>
    public ExecutionRuleTable? Rules { get; init; }
}
