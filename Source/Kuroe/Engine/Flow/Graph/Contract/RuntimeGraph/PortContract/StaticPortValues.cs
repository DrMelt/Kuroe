using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;

/// <summary>静态输入与常量输出的运行期取值：按编译期落定的结构终点取固定值、字面量、默认值、开始端口文本、运行期常量与容器转发文本，
/// 并按节点给出静态输入与常量输出文本视图。运行期常量与容器转发按实例读取，未产出时不进入视图。</summary>
/// <remarks>按流程图、开始端口文本、运行期常量来源与容器转发来源建立取值。</remarks>
/// <param name="graph">流程编译视图。</param>
/// <param name="startTexts">任务启动时确定的开始端口文本。</param>
/// <param name="runtime">运行期常量来源，未接任务运行状态时为空。</param>
/// <param name="forwarded">容器转发文本来源，未接任务运行状态时为空。</param>
public sealed class StaticPortValues(
    NodeGraph graph,
    IPortTexts startTexts,
    IRuntimeConstantSource? runtime = null,
    IForwardedTextSource? forwarded = null)
{
    private readonly NodeGraph _graph = graph;
    private readonly IPortTexts _startTexts = startTexts;
    private readonly IRuntimeConstantSource? _runtime = runtime;
    private readonly IForwardedTextSource? _forwarded = forwarded;

    /// <summary>执行节点的静态输入文本视图，未解析出的端口不在视图中。</summary>
    public IPortTexts For(ExecutableNode executable, InstanceId instance) =>
        new PortTexts(Resolve(executable.Path, instance,
            executable.Inputs.Where(input => ResolvedInput(executable, input.Name)).Select(input => input.Name), input: true));

    /// <summary>节点的常量输出文本视图，未解析出的端口不在视图中。</summary>
    public IPortTexts ConstantsFor(GraphNode node, InstanceId instance) =>
        new PortTexts(Resolve(node.Path, instance,
            node.Outputs.Where(output => output.IsConstant).Select(output => output.Name), input: false));

    /// <summary>执行节点的静态输入是否全部可以取值：结构解析成功，运行期常量与容器转发已经产出。</summary>
    public bool FullyResolved(ExecutableNode executable, InstanceId? instance = null) =>
        executable.Inputs
            .Where(input => ResolvedInput(executable, input.Name))
            .All(input => Resolved(_graph.StaticInputResolution(executable.Path, input.Name), instance));

    /// <summary>输入是否由 Bindings 提供常量读取。</summary>
    private bool ResolvedInput(ExecutableNode executable, PortName port) =>
        _graph.StaticInputResolution(executable.Path, port) is not null;

    /// <summary>解析结果是否可以取值，运行期常量与容器转发以是否已产出判定。</summary>
    private bool Resolved(StaticResolution? resolution, InstanceId? instance) =>
        resolution is { Error: null } found
        && (found.Kind switch
        {
            StaticSourceKind.RuntimeConstant => _runtime is not null
                && found.Source.Node is { } node
                && _runtime.Available(node, found.Port),
            StaticSourceKind.Forwarded => ForwardedResolved(found, instance),
            _ => true,
        });

    /// <summary>按节点与端口表解析文本，空值不进入结果。</summary>
    private Dictionary<PortName, string> Resolve(NodePath node, InstanceId instance, IEnumerable<PortName> ports, bool input)
    {
        Dictionary<PortName, string> texts = [];
        foreach (PortName port in ports)
        {
            StaticResolution? resolution = input
                ? _graph.StaticInputResolution(node, port)
                : _graph.ConstantResolution(node, port);
            if (Text(resolution, instance) is { Length: > 0 } text)
            {
                texts[port] = text;
            }
        }

        return texts;
    }

    /// <summary>按结构终点取文本，无法取值时为空。</summary>
    private string? Text(StaticResolution? resolution, InstanceId? instance) => resolution switch
    {
        null => null,
        { Kind: StaticSourceKind.StartFixed } found => found.Text,
        { Kind: StaticSourceKind.StartInjected } found => _startTexts.Text(found.Port),
        { Kind: StaticSourceKind.Literal } found => found.Text,
        { Kind: StaticSourceKind.RuntimeConstant } found when found.Source.Node is { } node => _runtime?.Text(node, found.Port),
        { Kind: StaticSourceKind.Forwarded } found => ForwardedText(found, instance),
        { Kind: StaticSourceKind.Default } found => found.Text,
        _ => null,
    };

    /// <summary>容器转发文本优先取实例建立时的文本，实例不可用时回退到容器输入端口的解析来源。</summary>
    private string? ForwardedText(StaticResolution found, InstanceId? instance)
    {
        string? text = instance is { } current && found.Source.Node is { } container
            ? _forwarded?.Text(current, container, found.Port)
            : null;

        return text ?? (found.Fallback is { } fallback ? Text(fallback, instance) : null);
    }

    /// <summary>容器转发是否可以取值：实例文本可用或回退来源可解析。</summary>
    private bool ForwardedResolved(StaticResolution found, InstanceId? instance) =>
        ForwardedText(found, instance) is not null
        || (found.Fallback is { } fallback && Resolved(fallback, instance));
}

/// <summary>容器转发文本来源：按实例、容器路径与输入端口取实例建立时固定的文本。</summary>
public interface IForwardedTextSource
{
    /// <summary>取容器实例的转发文本，未建立实例或端口不转发时为空。</summary>
    string? Text(InstanceId instance, NodePath container, PortName port);
}