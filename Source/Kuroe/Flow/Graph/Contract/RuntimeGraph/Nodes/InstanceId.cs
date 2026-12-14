using Kuroe.FlowDescription.Definition.Contract.Model;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Nodes;

/// <summary>一次容器实例的标识：父实例、容器路径与序号。根实例没有父实例与容器路径。</summary>
public sealed record InstanceId
{
    private InstanceId(
        InstanceId? parent,
        NodePath? containerPath,
        int sequence)
    {
        Parent = parent;
        ContainerPath = containerPath;
        Sequence = sequence;
    }

    /// <summary>任务根实例。</summary>
    public static InstanceId Root { get; } = new(null, null, 0);

    /// <summary>父实例，根实例为空。</summary>
    public InstanceId? Parent { get; }

    /// <summary>建立本实例的容器路径，根实例为空。</summary>
    public NodePath? ContainerPath { get; }

    /// <summary>同一父实例与容器路径下的建立序号，根实例为 0。</summary>
    public int Sequence { get; }

    /// <summary>是否任务根实例。</summary>
    public bool IsRoot => Parent is null;

    /// <summary>在父实例下建立子实例标识。</summary>
    public InstanceId Child(NodePath containerPath, int sequence) =>
        sequence > 0
            ? new InstanceId(this, containerPath, sequence)
            : throw new ArgumentOutOfRangeException(nameof(sequence));

    /// <summary>实例标识的展示文本。</summary>
    public string Text =>
        Parent is { } parent && ContainerPath is { } containerPath
            ? $"{parent.Text}/{containerPath.Value}#{Sequence}"
            : "root";

    /// <summary>实例标识的文本形式。</summary>
    public override string ToString() => Text;
}