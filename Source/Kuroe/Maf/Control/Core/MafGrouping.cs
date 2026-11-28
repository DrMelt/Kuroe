using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Maf.Definition;

namespace Kuroe.Maf.Control;

/// <summary>MAF 流程的容器分组：从定义中的容器节点还原层级、直接成员、端口与发布次数。</summary>
internal static class MafGrouping
{
    /// <summary>一个分组的路径、直接成员与容器定义；代码定义的流程没有容器定义。</summary>
    internal sealed record Group(MafPath Path, IReadOnlyList<string> Members, MafContainer? Container = null);

    /// <summary>按流程定义建立全部分组，根级分组在前。</summary>
    internal static IReadOnlyList<Group> Build(MafFlowDefinition definition) =>
        definition.Containers.Count > 0
            ? FromContainers(definition)
            : FromSteps(definition.Steps);

    /// <summary>建立分组展示视图，状态由成员状态推导，发布次数取容器进展。</summary>
    internal static IReadOnlyList<FlowGroupView> Views(
        IReadOnlyList<Group> groups,
        IReadOnlyDictionary<string, FlowItemState> stepStates,
        IReadOnlyDictionary<MafNodeId, int>? publications = null)
    {
        Dictionary<string, FlowItemState> states = [];
        List<FlowGroupView> views = [];
        foreach (Group group in groups.OrderByDescending(group => group.Path.Levels.Count))
        {
            FlowItemState[] memberStates = [.. group.Members
                .Select(member => stepStates.GetValueOrDefault(member, states.GetValueOrDefault(member, FlowItemState.Pending)))];
            FlowItemState state = Aggregate(memberStates);
            states[group.Path.Value] = state;
            views.Add(new FlowGroupView(group.Path.Value, group.Path.Label ?? group.Path.Value, group.Members)
            {
                ParentGroupPath = group.Path.Parent?.Value,
                State = state,
                TypeName = group.Container?.TypeName ?? "Container",
                Inputs = group.Container is { } inputs
                    ? [.. inputs.Gates.Select(Gate)]
                    : [],
                Outputs = group.Container is { } container
                    ? [.. container.Outputs.Select(Output)]
                    : [],
                MaxExecutions = group.Container?.MaxExecutions ?? int.MaxValue,
                PublicationCount = group.Container is { } published
                    ? publications?.GetValueOrDefault(published.Id) ?? 0
                    : 0,
            });
        }

        return [.. views.OrderBy(view => view.Path.Split('/').Length)];
    }

    private static IReadOnlyList<Group> FromContainers(MafFlowDefinition definition)
    {
        Dictionary<MafNodeId, string> members = [];
        foreach (MafNodeId id in definition.Steps.Select(step => step.Id))
        {
            members[id] = id.Value;
        }

        foreach (MafContainer container in definition.Containers)
        {
            members[container.Id] = container.Path.Value;
        }

        return
        [
            .. definition.Containers
                .OrderBy(container => container.Path.Levels.Count)
                .Select(container => new Group(
                    container.Path,
                    [.. container.Members
                        .Select(member => members.GetValueOrDefault(member))
                        .OfType<string>()],
                    container)),
        ];
    }

    private static IReadOnlyList<Group> FromSteps(IReadOnlyList<MafStep> steps)
    {
        Dictionary<string, MafPath> paths = [];
        List<Group> groups = [];
        foreach (MafStep step in steps)
        {
            for (MafPath? current = step.Path.Parent; current is { } path; current = path.Parent)
            {
                if (paths.TryAdd(path.Value, path))
                {
                    groups.Add(new Group(path, []));
                }
            }
        }

        Dictionary<string, List<string>> members = groups.ToDictionary(
            group => group.Path.Value,
            _ => new List<string>());
        foreach (MafStep step in steps)
        {
            if (step.Path.Parent is { } parent)
            {
                Add(members, parent, step.Id.Value);
            }
        }

        foreach (MafPath path in groups.Select(group => group.Path))
        {
            if (path.Parent is { } parent)
            {
                Add(members, parent, path.Value);
            }
        }

        return [.. groups
            .OrderBy(group => group.Path.Levels.Count)
            .Select(group => new Group(group.Path, members[group.Path.Value]))];
    }

    private static FlowPortView Gate(MafContainerGate gate) =>
        new(gate.Port.Value, MafPortView.Kind(gate.Kind), null, gate.CarriesTrigger);

    private static FlowPortView Output(MafContainerOutput output) =>
        new(output.Port.Value, MafPortView.Kind(output.Kind), null, output.Trigger)
        {
            Constant = output.Constant,
        };

    private static void Add(Dictionary<string, List<string>> members, MafPath parent, string member)
    {
        if (!members.TryGetValue(parent.Value, out List<string>? values))
        {
            values = [];
            members[parent.Value] = values;
        }

        if (!values.Contains(member))
        {
            values.Add(member);
        }
    }

    private static FlowItemState Aggregate(FlowItemState[] states)
    {
        if (states.Length == 0)
        {
            return FlowItemState.Pending;
        }

        if (states.Contains(FlowItemState.Blocked))
        {
            return FlowItemState.Blocked;
        }

        if (states.Contains(FlowItemState.Running))
        {
            return FlowItemState.Running;
        }

        if (states.Contains(FlowItemState.Canceled))
        {
            return FlowItemState.Canceled;
        }

        return states.All(state => state == FlowItemState.Done)
            ? FlowItemState.Done
            : FlowItemState.Pending;
    }
}