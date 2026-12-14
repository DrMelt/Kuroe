using Kuroe.FlowDescription.Description.Contract.Reporting;
using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Compilation.Library;

/// <summary>节点库定义的校验：结构合法、端口声明、子树自包含。展开在 <see cref="NodeTreeExpander"/> 里进行。</summary>
internal static class NodeLibraryRules
{
    /// <summary>校验节点库：定义结构与子树自包含。各流程随后按节点库展开。同名覆盖与重复节点名报告在注册处完成，
    /// 这里看到的是去重后的定义表。类型的形状由节点持有的类型描述给出，判定分派到哪一支。</summary>
    public static ErrorOr<Success> Validate(NodeLibrary library)
    {
        List<Error> errors = [];
        IReadOnlyList<NodeSpec> definitions = library.All();
        var byName = ValidateDefinitions(definitions, errors);

        foreach (NodeSpec node in definitions)
        {
            node.Type?.Validate(node, NodeScope.Library, errors.Add);

            if (ShapeOf(node) is { Organizes: true } && node.Nodes is { Count: > 0 } members)
            {
                CheckContainer(node, members, byName, errors);
            }
        }

        return errors.Count > 0 ? errors : Result.Success;
    }

    /// <summary>节点持有的类型形状，引用节点为空。</summary>
    private static NodeTypeShape? ShapeOf(NodeSpec node) => node.Type?.Shape;

    private static Dictionary<NodeName, NodeSpec> ValidateDefinitions(
        IReadOnlyList<NodeSpec> definitions,
        List<Error> errors)
    {
        var byName = new Dictionary<NodeName, NodeSpec>();
        foreach (NodeSpec node in definitions)
        {
            if (node.Use is not null)
            {
                errors.Add(NodeScope.Library.Node(node.Label.Value, "定义条目不能是引用。"));
                continue;
            }

            string identityLabel = string.IsNullOrWhiteSpace(node.Name?.Value) ? "(未命名)" : node.Label.Value;
            List<Error> identityErrors = [];
            node.CheckIdentity(NodeRuleContext.LibraryDefinition, message =>
                identityErrors.Add(NodeScope.Library.Node(identityLabel, message)));
            if (identityErrors.Count > 0)
            {
                errors.AddRange(identityErrors);
                continue;
            }

            if (node.Name is not { } name)
            {
                continue;
            }

            byName[name] = node;

            node.Check(NodeRuleContext.LibraryDefinition, message =>
                errors.Add(NodeScope.Library.Node(node.Label.Value, message)));
        }

        return byName;
    }

    /// <summary>校验容器子树：整棵子树标签扁平唯一，成员引用存在且结构合法，<see cref="NodeSpec.From"/> 全部落在子树或声明端口内。</summary>
    private static void CheckContainer(
        NodeSpec container,
        IReadOnlyList<NodeSpec> members,
        Dictionary<NodeName, NodeSpec> byName,
        List<Error> errors)
    {
        NodeSpec? find(NodeName name) => byName.GetValueOrDefault(name);
        HashSet<NodeLabel> subtreeLabels = ContainerScopeRules.SubtreeLabels(members, find);

        var subtreeOutputs = new Dictionary<NodeLabel, IReadOnlyList<Port>>();
        CollectSubtreeOutputs(members, byName, subtreeOutputs);

        if (container.Outputs.Count > 0 || container.Publish is not null)
        {
            CheckContainerPublish(container, subtreeLabels, subtreeOutputs, errors);
        }

        var literalLabels = new HashSet<NodeLabel>();
        CheckLiteralLabels(members, literalLabels, container, errors);

        ContainerScopeRules.Check(container, members, find, (member, message) =>
            errors.Add(NodeScope.Library.Node(member.Label.Value, message)));

        foreach (NodeSpec member in members)
        {
            member.Type?.Validate(member, NodeScope.Library, errors.Add);
            CheckMember(member, byName, errors);
            member.CheckBindings(message =>
                errors.Add(NodeScope.Library.Node(member.Label.Value, message)));
            if (member.Spec is not null)
            {
                member.CheckBindingCoverage(member.DeclaredInputs, container: false, message =>
                    errors.Add(NodeScope.Library.Node(member.Label.Value, message)));
            }

            member.CheckInterface(ShapeOf(member), message =>
                errors.Add(NodeScope.Library.Node(member.Label.Value, message)));
            member.CheckOutputValidation(message =>
                errors.Add(NodeScope.Library.Node(member.Label.Value, message)));
            if (member.Nodes is { Count: > 0 })
            {
                CheckContainer(member, member.Nodes, byName, errors);
            }
        }
    }

    /// <summary>收集子树内全部节点的输出端口表，供容器输出端口的绑定目标校验。被引用节点取定义上的端口表。</summary>
    private static void CollectSubtreeOutputs(
        IReadOnlyList<NodeSpec> nodes,
        Dictionary<NodeName, NodeSpec> byName,
        Dictionary<NodeLabel, IReadOnlyList<Port>> outputs)
    {
        foreach (NodeSpec node in nodes)
        {
            NodeSpec declared = node.Use is { } use && byName.TryGetValue(use, out NodeSpec? definition)
                ? definition
                : node;
            if (declared.Outputs.Count > 0)
            {
                outputs[node.Label] = declared.Outputs;
            }

            if (node.Nodes is { Count: > 0 })
            {
                CollectSubtreeOutputs(node.Nodes, byName, outputs);
            }
        }
    }

    /// <summary>容器发布配置：输出来源与发布触发都必须是子树成员的端口；来源类型与常量性必须与输出一致。</summary>
    private static void CheckContainerPublish(
        NodeSpec container,
        HashSet<NodeLabel> subtreeLabels,
        Dictionary<NodeLabel, IReadOnlyList<Port>> subtreeOutputs,
        List<Error> errors)
    {
        NodePublish? publish = container.Publish;
        if (publish is null)
        {
            return;
        }

        if (publish.Trigger is { } trigger)
        {
            if (trigger.Source is not { } triggerLabel || !subtreeLabels.Contains(triggerLabel))
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value,
                    $"Publish.Trigger 的来源 {trigger.Display} 不在容器 {container.Label} 的子树里。"));
            }
            else if (!subtreeOutputs.TryGetValue(triggerLabel, out IReadOnlyList<Port>? triggerPorts)
                || triggerPorts.Find(trigger.Port) is not { } triggerPort)
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value,
                    $"Publish.Trigger 的来源 {trigger.Display} 没有输出端口 {trigger.Port.Value}。"));
            }
            else if (!triggerPort.Trigger)
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value,
                    $"Publish.Trigger 的来源 {trigger.Display} 不是触发端口。"));
            }
        }

        foreach ((PortName outputName, PortRef target) in publish.Sources)
        {
            if (container.Outputs.Find(outputName) is not { } output)
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value,
                    $"Publish.Sources 的键 {outputName.Value} 不是容器输出端口。"));
                continue;
            }

            if (target.Source is not { } sourceLabel || !subtreeLabels.Contains(sourceLabel))
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value,
                    $"容器输出端口 {outputName.Value} 的来源 {target.Display} 不在容器 {container.Label} 的子树里。"));
                continue;
            }

            if (!subtreeOutputs.TryGetValue(sourceLabel, out IReadOnlyList<Port>? memberPorts)
                || memberPorts.Find(target.Port) is not { } memberPort)
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value,
                    $"容器输出端口 {outputName.Value} 的来源 {target.Display} 没有输出端口 {target.Port.Value}。"));
                continue;
            }

            foreach (string message in OutputSourceRules.Check(output, memberPort.Type, memberPort.IsConstant, target.Display))
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value, message));
            }
        }
    }

    /// <summary>字面子树全部成员标签唯一。实例化时成员标签映射进同一个作用域，重复会折叠歧义。</summary>
    private static void CheckLiteralLabels(
        IReadOnlyList<NodeSpec> nodes,
        HashSet<NodeLabel> seen,
        NodeSpec container,
        List<Error> errors)
    {
        foreach (NodeSpec node in nodes)
        {
            if (node.Label.Value.Contains('@'))
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value, $"成员标签 {node.Label} 不能含 @，@ 是端口引用的分隔符。"));
            }
            else if (!seen.Add(node.Label))
            {
                errors.Add(NodeScope.Library.Node(container.Label.Value, $"成员标签 {node.Label} 在容器子树内重复。"));
            }

            if (node.Nodes is { Count: > 0 })
            {
                CheckLiteralLabels(node.Nodes, seen, container, errors);
            }
        }
    }

    /// <summary>校验容器的一个成员：结构不混用、引用存在。作用域来源由 <see cref="ContainerScopeRules"/> 判定。</summary>
    private static void CheckMember(
        NodeSpec member,
        Dictionary<NodeName, NodeSpec> byName,
        List<Error> errors)
    {
        if (member.Use is { } use)
        {
            if (!byName.ContainsKey(use))
            {
                errors.Add(NodeScope.Library.Node(member.Label.Value, $"引用的节点 {use} 不在节点库。"));
            }

            if (member.Spec is not null || member.Nodes is not null)
            {
                errors.Add(NodeScope.Library.Node(member.Label.Value, "引用成员不能同时声明执行配置或子节点。"));
            }
        }
        else if (member.Spec is not null && member.Nodes is { Count: > 0 })
        {
            errors.Add(NodeScope.Library.Node(member.Label.Value, "成员不能同时声明执行配置与子节点。"));
        }
        else if (member.Spec is null && member.Nodes is not { Count: > 0 })
        {
            errors.Add(NodeScope.Library.Node(member.Label.Value, "成员必须声明执行配置或子节点或引用。"));
        }

        if (member.Use is not null && member.MaxExecutions is { } referenceLimit && referenceLimit < 1)
        {
            errors.Add(NodeScope.Library.Node(member.Label.Value, "MaxExecutions 必须是正整数。"));
        }
    }
}
