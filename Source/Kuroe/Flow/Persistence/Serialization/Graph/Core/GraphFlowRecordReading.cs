using Kuroe.Flow.Record.Contract;
using Kuroe.Flow.Graph.Contract.Graph.Record;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;

namespace Kuroe.Flow.Persistence.Serialization.Graph;

/// <summary>存档形状到图流程记录的映射。</summary>
internal static class GraphFlowRecordReading
{
    public static GraphFlowDefinitionRecord ReadDefinition(GraphFlowDefinitionData dto) =>
        new(
            new FlowName(RequiredText(dto.Name, "流程名")),
            RequiredText(dto.Nodes, "节点库文档"),
            RequiredText(dto.Flow, "流程文档"));

    public static GraphFlowStateRecord ReadState(GraphFlowStateData dto)
    {
        TaskStartData start = dto.Start ?? throw new FormatException("存档缺少开始状态。");
        SchedulerSeedData pending = dto.Pending ?? throw new FormatException("存档缺少调度种子。");
        if (dto.ExecutionInstances is not { } instances)
        {
            throw new FormatException("存档缺少执行实例。");
        }

        List<FlowStepPath> seed =
        [
            .. (pending.Targets ?? []).Select(path =>
                new FlowStepPath([.. ReadPath(path, "调度目标").Levels.Select(level => level.Value)])),
        ];

        return new GraphFlowStateRecord(
            new TaskStartSnapshot(
                new StartInputs(
                [
                    .. (start.Inputs ?? []).Select(input => new StartInput(
                        ReadPort(input.Port, "开始输入端口"),
                        RequiredText(input.Text, "开始输入文本"))),
                ]),
                ReadTexts(start.StartTexts)),
            [.. (dto.Nodes ?? []).Select(ReadNode)],
            [.. (dto.Ports ?? []).Select(ReadPortPublication)],
            new FlowSeed([.. seed.Distinct()]),
            [.. instances.Select(instance => new GraphExecutionInstanceRecord(
                new ExecutionId(instance.Execution),
                ReadInstanceId(instance.Instance, "执行实例")))]);
    }

    private static NodeRecord ReadNode(NodeData dto)
    {
        NodePath path = ReadPath(dto.Path, "节点路径");
        NodeCommonRecord common = ReadCommon(dto.Common);

        return dto.Kind switch
        {
            "Executable" => new ExecutableNodeRecord(path, common),
            "Container" => new ContainerNodeRecord(
                path,
                common,
                [.. (dto.Instances ?? throw new FormatException($"容器节点 {path} 缺少实例记录。")).Select(ReadContainerInstance)],
                dto.CurrentInstance is { } current ? ReadInstanceId(current, "容器当前实例") : null),
            _ => throw new FormatException($"未知的节点记录种类 {dto.Kind}。"),
        };
    }

    private static ContainerInstanceRecord ReadContainerInstance(ContainerInstanceData dto)
    {
        InstanceId id = ReadInstanceId(dto.Id, "容器实例标识");
        List<InstanceNodeRecord> nodes = [];
        foreach (InstanceNodeData node in dto.Nodes ?? throw new FormatException($"容器实例 {id.Text} 缺少节点记录。"))
        {
            if (node.Ports is not { } ports)
            {
                throw new FormatException($"实例节点 {node.Path?.Levels?.LastOrDefault()} 缺少端口记录。");
            }

            nodes.Add(new InstanceNodeRecord(
                ReadPath(node.Path, "实例节点路径"),
                ReadCommon(node.Common),
                [.. ports.Select(ReadPortPublication)]));
        }

        Dictionary<PortName, string> texts = [];
        foreach ((string port, string text) in dto.InputTexts ?? [])
        {
            texts[ReadPort(port, "容器转发端口")] = text;
        }

        return new ContainerInstanceRecord(id, nodes, texts);
    }

    /// <summary>按父实例、容器路径与序号还原实例标识。</summary>
    private static InstanceId ReadInstanceId(InstanceData? dto, string field)
    {
        if (dto is null)
        {
            throw new FormatException($"存档缺少{field}。");
        }

        if (dto.Parent is null)
        {
            if (dto.ContainerPath is not null || dto.Sequence != 0)
            {
                throw new FormatException($"存档的{field}形状不合法。");
            }

            return InstanceId.Root;
        }

        if (dto.ContainerPath is not { } containerPath
            || dto.Sequence is not { } sequence
            || sequence <= 0)
        {
            throw new FormatException($"存档的{field}形状不合法。");
        }

        return ReadInstanceId(dto.Parent, field)
            .Child(ReadPath(containerPath, $"{field}容器路径"), sequence);
    }

    private static NodeBlock? ReadBlock(NodeBlockData? dto)
    {
        if (dto is null)
        {
            return null;
        }

        ExecutionId? execution = dto.Execution is { } id ? new ExecutionId(id) : null;
        DateTimeOffset at = dto.At ?? throw new FormatException("节点阻塞缺少时刻。");

        return new NodeBlock(RequiredText(dto.Summary, "阻塞原因"), execution, at);
    }

    private static NodeCommonRecord ReadCommon(NodeCommonData? dto)
    {
        if (dto is null)
        {
            throw new FormatException("节点记录缺少公共状态。");
        }

        return new NodeCommonRecord(
            dto.Revision,
            dto.Executions,
            dto.LastInputGroup,
            [.. (dto.Consumed ?? []).Select(entry => new ConsumedRevisionRecord(
                entry.Source is null ? null : ReadPath(entry.Source, "已消费来源"),
                entry.Port is null ? null : new PortName(entry.Port),
                entry.Revision))],
            dto.ActivePublicationRevision,
            dto.ForceRerun,
            ReadInstanceId(dto.Instance, "节点实例"),
            ReadBlock(dto.Block),
            [.. (dto.RerunTargets ?? []).Select(target => ReadPath(target, "重新执行目标"))]);
    }

    private static PortPublicationRecord ReadPortPublication(PortPublicationData dto) =>
        new(
            ReadPath(dto.Node, "端口记录节点"),
            ReadPort(dto.Port, "端口记录端口"),
            dto.Revision,
            dto.At,
            dto.Trigger,
            [
                .. (dto.Values ?? []).Select(value => new PublicationValueRecord(
                    ReadContextSource(value.Origin),
                    value.Text ?? string.Empty)),
            ]);

    private static ContextSourceRecord ReadContextSource(ContextSourceData? dto)
    {
        if (dto is null)
        {
            throw new FormatException("输入取值缺少出处。");
        }

        return new ContextSourceRecord(
            dto.Kind,
            dto.Execution is { } execution ? new ExecutionId(execution) : null,
            dto.Node is null ? null : ReadPath(dto.Node, "出处节点"),
            dto.Port is null ? null : new PortName(dto.Port));
    }

    private static Dictionary<PortName, string> ReadTexts(Dictionary<string, string>? values) =>
        values is null
            ? []
            : values.ToDictionary(pair => new PortName(pair.Key), pair => pair.Value);

    private static PortName ReadPort(string? text, string field) =>
        new(RequiredText(text, field));

    private static NodePath ReadPath(NodePathData? dto, string field)
    {
        if (dto?.Levels is null || dto.Levels.Count == 0)
        {
            throw new FormatException($"存档缺少{field}。");
        }

        return new NodePath([.. dto.Levels.Select(level => new NodeLabel(level))]);
    }

    private static string RequiredText(string? text, string field) =>
        string.IsNullOrWhiteSpace(text)
            ? throw new FormatException($"存档缺少{field}。")
            : text;
}
