using Kuroe.FlowDescription.Description.Contract.Reporting;
using ErrorOr;
using Kuroe.FlowDescription.Compilation.Contract;
using Kuroe.FlowDescription.Compilation.NodeType;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Compilation.Description;

/// <summary>流程描述到授权模型的构造：字段映射、缺省值与形状驱动的结构，不判断模型不变量。</summary>
internal sealed class FlowModelBuilder(INodeTypeDescriptionRegistry types, IPortTypeRegistry? ports = null)
{
    private readonly IPortTypeRegistry _ports = ports ?? new PortTypeRegistry();

    /// <summary>把描述里的流程逐条构造成授权模型，错误一次给全。</summary>
    public ErrorOr<IReadOnlyList<FlowDefinition>> Build(FlowDescriptionSet document)
    {
        List<FlowDefinition> flows = [];
        List<Error> errors = [];

        foreach (FlowEntry flow in document.Flows)
        {
            ErrorOr<FlowName> name = FlowName.Create(flow.Name);
            if (name.IsError)
            {
                errors.AddRange(name.ErrorsOrEmptyList);
                continue;
            }

            List<Error> flowErrors = [];
            ErrorOr<FlowDefinition> built = BuildFlow(name.Value, flow, flowErrors);
            if (built.IsSuccess && flowErrors.Count == 0)
            {
                flows.Add(built.Value);
            }
            else
            {
                errors.AddRange(flowErrors);
            }
        }

        return errors.Count > 0 ? errors : flows;
    }

    /// <summary>把描述顶层的节点库定义构造成模型定义，错误一次给全。</summary>
    public ErrorOr<IReadOnlyList<NodeSpec>> BuildLibrary(IReadOnlyList<NodeDefinitionDescription> nodes)
    {
        List<NodeSpec> definitions = [];
        List<Error> errors = [];
        foreach (NodeDefinitionDescription node in nodes)
        {
            List<Error> nodeErrors = [];
            ErrorOr<NodeSpec> built = ToDefinition(node, NodeScope.Library, nodeErrors);
            if (built.IsSuccess && nodeErrors.Count == 0)
            {
                definitions.Add(built.Value);
            }
            else
            {
                errors.AddRange(nodeErrors);
            }
        }

        return errors.Count > 0 ? errors : definitions;
    }

    private ErrorOr<FlowDefinition> BuildFlow(FlowName name, FlowEntry flow, List<Error> errors)
    {
        NodeScope scope = NodeScope.Flow(name.Value);

        ErrorOr<IReadOnlyList<Port>> ports = ToPorts(flow.StartPorts, scope, "开始");
        if (ports.IsError)
        {
            errors.AddRange(ports.ErrorsOrEmptyList);
            return ports.ErrorsOrEmptyList;
        }

        if (flow.Root is null)
        {
            errors.Add(FlowErrors.Body(name.Value, "流程缺少根节点。"));

            return errors;
        }

        ErrorOr<NodeSpec> root = ToNode(flow.Root, scope, errors);
        if (root.IsError)
        {
            return root.ErrorsOrEmptyList;
        }

        return new FlowDefinition(name, flow.Description, ports.Value, root.Value);
    }

    private ErrorOr<NodeSpec> ToNode(NodeDescription document, NodeScope scope, List<Error> errors) => document switch
    {
        NodeReferenceDescription reference => ToReference(reference, scope, errors),
        NodeDefinitionDescription definition => ToDefinition(definition, scope, errors),
        _ => scope.Node(string.Empty, "不认识的节点描述。"),
    };

    private static ErrorOr<NodeSpec> ToReference(NodeReferenceDescription document, NodeScope scope, List<Error> errors)
    {
        string label = document.Label;
        ErrorOr<IReadOnlyList<FromGroup>> from = ToFrom(document.From, scope, label);
        if (from.IsError)
        {
            errors.AddRange(from.ErrorsOrEmptyList);
        }

        ErrorOr<Dictionary<PortName, PortRef>?> bindings = ToBindings(document.Bindings, scope, label);
        if (bindings.IsError)
        {
            errors.AddRange(bindings.ErrorsOrEmptyList);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return NodeSpec.Reference(new NodeLabel(label), new NodeName(document.Use)) with
        {
            From = from.Value,
            Emission = ToEmission(document.Emission),
            MaxExecutions = document.MaxExecutions,
            Bindings = bindings.Value,
        };
    }

    private ErrorOr<NodeSpec> ToDefinition(NodeDefinitionDescription document, NodeScope scope, List<Error> errors)
    {
        string label = document.Name;
        if (string.IsNullOrWhiteSpace(document.Kind))
        {
            errors.Add(scope.Node(label,
                $"节点必须声明 Kind，可用类型名：{string.Join("、", types.Kinds.Select(item => item.Value))}。"));

            return errors;
        }

        if (types.Find(document.Kind) is not { } description)
        {
            errors.Add(scope.Node(label,
                $"节点类型名 {document.Kind} 未注册，可用类型名：{string.Join("、", types.Kinds.Select(item => item.Value))}。"));

            return errors;
        }

        NodeTypeShape shape = description.Shape;
        CheckDescriptionShape(document, shape, scope, errors);

        ErrorOr<IReadOnlyList<InputPort>> inputs = ToInputs(document.Inputs, scope, label);
        if (inputs.IsError)
        {
            errors.AddRange(inputs.ErrorsOrEmptyList);

            return errors;
        }

        IReadOnlyList<Port> outputs;
        if (shape.Organizes)
        {
            ErrorOr<IReadOnlyList<Port>> parsed = ToPorts(document.Outputs, scope, label);
            if (parsed.IsError)
            {
                errors.AddRange(parsed.ErrorsOrEmptyList);
                outputs = [];
            }
            else
            {
                outputs = parsed.Value;
            }
        }
        else
        {
            outputs = ToOutputs(document, shape, inputs.Value, scope, label, errors);
        }

        ErrorOr<IReadOnlyList<FromGroup>> from = ToFrom(document.From, scope, label);
        if (from.IsError)
        {
            errors.AddRange(from.ErrorsOrEmptyList);
        }

        ErrorOr<Dictionary<PortName, PortRef>?> bindings = ToBindings(document.Bindings, scope, label);
        if (bindings.IsError)
        {
            errors.AddRange(bindings.ErrorsOrEmptyList);
        }

        ErrorOr<IReadOnlyDictionary<PortName, ForwardMode>> forwarding =
            ToForwarding(document.Forwarding, scope, label);
        if (forwarding.IsError)
        {
            errors.AddRange(forwarding.ErrorsOrEmptyList);
        }

        NodePublish? publish = ToPublish(document.Publish, scope, label, errors);
        OutputValidation? validation = ToOutputValidation(document.OutputValidation, scope, label, errors);

        INodeType? type = NodeParameterReader.Read(description, document.Parameters, scope, new NodeLabel(label), errors.Add);

        List<NodeSpec>? children = null;
        if (document.Nodes is { Count: > 0 } nodes)
        {
            children = [];
            foreach (NodeDescription child in nodes)
            {
                ErrorOr<NodeSpec> built = ToNode(child, scope, errors);
                if (built.IsSuccess)
                {
                    children.Add(built.Value);
                }
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        IReadOnlyDictionary<PortName, ForwardMode> forwardingValue = shape.Organizes
            ? MergeForwarding(inputs.Value, document)
            : forwarding.Value;

        return new NodeSpec
        {
            Name = new NodeName(label),
            Label = new NodeLabel(label),
            Type = type,
            Inputs = inputs.Value,
            Outputs = outputs,
            Publish = publish,
            From = from.Value,
            Bindings = bindings.Value,
            Forwarding = forwardingValue,
            Nodes = children,
            MaxExecutions = shape.Organizes ? document.MaxExecutions : null,
            Spec = shape.Organizes
                ? null
                : new ExecutableSpec
                {
                    Emission = ToEmission(document.Emission) ?? NodeEmission.Repeated,
                    MaxExecutions = document.MaxExecutions,
                    OutputValidation = validation,
                },
        };
    }

    /// <summary>检查描述字段与节点形状的互斥：库定义不写输入绑定，容器不写执行字段。</summary>
    private static void CheckDescriptionShape(
        NodeDefinitionDescription document,
        NodeTypeShape shape,
        NodeScope scope,
        List<Error> errors)
    {
        void Fail(string message) => errors.Add(scope.Node(document.Name, message));

        if (shape.Organizes)
        {
            if (document.Nodes is not { Count: > 0 })
            {
                Fail("容器节点必须声明子节点。");
            }

            if (document.Bindings is not null && scope.IsLibrary)
            {
                Fail("库节点定义不接线，不能声明输入绑定。");
            }

            if (document.Emission is not null)
            {
                Fail("容器节点不是执行节点，不支持 Emission。");
            }

            if (document.OutputValidation is not null)
            {
                Fail("容器节点不是执行节点，不能声明输出校验规则。");
            }

            return;
        }

        if (document.Nodes is { Count: > 0 })
        {
            Fail($"{document.Kind} 节点不能声明子节点，子节点只属于容器。");
        }
    }

    private ErrorOr<IReadOnlyList<InputPort>> ToInputs(
        IReadOnlyList<InputPortDescription> entries,
        NodeScope scope,
        string nodeLabel)
    {
        List<InputPort> result = [];
        List<Error> errors = [];
        foreach (InputPortDescription entry in entries)
        {
            ErrorOr<PortName> name = PortName.Create(entry.Name);
            if (name.IsError)
            {
                errors.Add(scope.Node(nodeLabel, name.FirstError.Description));
                continue;
            }

            PortType? type = null;
            if (entry.Type is { } typeName)
            {
                if (!_ports.TryParse(typeName, out PortType parsed))
                {
                    errors.Add(scope.Node(nodeLabel, $"端口类型 {typeName} 未注册。"));
                    continue;
                }

                type = parsed;
            }

            result.Add(new InputPort(
                name.Value,
                type,
                ToDescription(entry.Description),
                entry.Default,
                entry.Optional));
        }

        return errors.Count > 0 ? errors : result;
    }

    private IReadOnlyList<Port> ToOutputs(
        NodeDefinitionDescription document,
        NodeTypeShape shape,
        IReadOnlyList<InputPort> inputs,
        NodeScope scope,
        string nodeLabel,
        List<Error> errors)
    {
        switch (shape.Outputs)
        {
            case OutputDeclaration.Given given:
                if (document.Outputs.Count > 0)
                {
                    errors.Add(scope.Node(nodeLabel, $"{document.Kind}节点不声明输出端口，对外端口由类型给出。"));
                }

                return given.Ports;

            case OutputDeclaration.DerivedFromInputs:
                if (document.Outputs.Count > 0)
                {
                    errors.Add(scope.Node(nodeLabel, $"{document.Kind}节点不声明输出端口，对外端口取自身输入端口。"));
                }

                return ForwardedPorts(inputs);

            case OutputDeclaration.Declared:
                break;

            default:
                throw new InvalidOperationException($"不认识的输出声明 {shape.Outputs.GetType().Name}。");
        }

        ErrorOr<IReadOnlyList<Port>> parsed = ToPorts(document.Outputs, scope, nodeLabel);
        if (parsed.IsError)
        {
            errors.AddRange(parsed.ErrorsOrEmptyList);

            return [];
        }

        return parsed.Value;
    }

    /// <summary>派生对外端口：取自身全部输入端口，只转发内容。批准事件不放行输入的触发值，输出不声明触发模式。</summary>
    private static IReadOnlyList<Port> ForwardedPorts(IReadOnlyList<InputPort> inputs) =>
        [.. inputs.Select(input => new Port(
                input.Name,
                input.Type,
                input.Description,
                mode: PortMode.Plain))];

    private ErrorOr<IReadOnlyList<Port>> ToPorts(
        IReadOnlyList<PortDescription> entries,
        NodeScope scope,
        string nodeLabel)
    {
        List<Port> result = [];
        List<Error> errors = [];
        foreach (PortDescription entry in entries)
        {
            ErrorOr<PortName> name = PortName.Create(entry.Name);
            if (name.IsError)
            {
                errors.AddRange(name.ErrorsOrEmptyList.Select(error => scope.At(nodeLabel, error)));
                continue;
            }

            PortType type = PortTypes.Text;
            if (entry.Type is { } typeName && !_ports.TryParse(typeName, out type))
            {
                errors.Add(scope.Node(nodeLabel, $"端口类型 {typeName} 未注册。"));
                continue;
            }

            result.Add(new Port(
                name.Value,
                type,
                ToDescription(entry.Description),
                entry.Value,
                ToPortMode(entry.Mode),
                entry.Default));
        }

        return errors.Count > 0 ? errors : result;
    }

    /// <summary>把容器发布配置转成模型：触发与输出来源都只接受 成员@端口 引用。</summary>
    private static NodePublish? ToPublish(
        PublishDescription? description,
        NodeScope scope,
        string nodeLabel,
        List<Error> errors)
    {
        if (description is null)
        {
            return null;
        }

        List<Error> publishErrors = [];
        PortRef? trigger = null;
        if (description.Trigger is { } triggerText)
        {
            ErrorOr<PortRef> parsed = ParsePortRef(triggerText);
            if (parsed.IsError)
            {
                publishErrors.AddRange(parsed.ErrorsOrEmptyList.Select(error => scope.At(nodeLabel, error)));
            }
            else if (parsed.Value.Source is null)
            {
                publishErrors.Add(scope.Node(nodeLabel, "Publish.Trigger 只写 成员@端口。"));
            }
            else
            {
                trigger = parsed.Value;
            }
        }

        Dictionary<PortName, PortRef> sources = [];
        IReadOnlyDictionary<string, string> sourceEntries = description.Sources ?? new Dictionary<string, string>();
        foreach ((string name, string text) in sourceEntries)
        {
            ErrorOr<PortName> port = PortName.Create(name);
            if (port.IsError)
            {
                publishErrors.AddRange(port.ErrorsOrEmptyList.Select(error => scope.At(nodeLabel, error)));
                continue;
            }

            ErrorOr<PortRef> parsed = ParsePortRef(text);
            if (parsed.IsError)
            {
                publishErrors.AddRange(parsed.ErrorsOrEmptyList.Select(error => scope.At(nodeLabel, error)));
                continue;
            }

            if (parsed.Value.Source is null)
            {
                publishErrors.Add(scope.Node(nodeLabel,
                    $"Publish.Sources 的输出端口 {port.Value} 只写 成员@端口。"));
                continue;
            }

            if (!sources.TryAdd(port.Value, parsed.Value))
            {
                publishErrors.Add(scope.Node(nodeLabel,
                    $"Publish.Sources 的输出端口 {port.Value} 重复。"));
            }
        }

        if (publishErrors.Count > 0)
        {
            errors.AddRange(publishErrors);

            return null;
        }

        return new NodePublish(trigger, sources);
    }

    /// <summary>把描述里的输出校验规则表转成模型：规则名原样保留，表达式按五类形状递归映射，端口名按端口名规则解析。</summary>
    private static OutputValidation? ToOutputValidation(
        OutputValidationDescription? description,
        NodeScope scope,
        string nodeLabel,
        List<Error> errors)
    {
        if (description is not { Rules.Count: > 0 } declared)
        {
            return null;
        }

        List<OutputRule> rules = [];
        foreach (OutputRuleDescription rule in declared.Rules)
        {
            OutputExpression? expression = ToOutputExpression(rule.Expression, rule.Name, scope, nodeLabel, errors);
            if (expression is null)
            {
                continue;
            }

            rules.Add(new OutputRule(rule.Name, expression, rule.Message));
        }

        return rules.Count == 0 ? null : new OutputValidation(rules);
    }

    /// <summary>把一条规则的表达式递归转成模型，端口名不合法时按节点作用域报错。</summary>
    private static OutputExpression? ToOutputExpression(
        OutputExpressionDescription expression,
        string rule,
        NodeScope scope,
        string nodeLabel,
        List<Error> errors)
    {
        switch (expression)
        {
            case OutputExpressionDescription.All all:
                return ToOperands(all.Operands, rule, scope, nodeLabel, errors) is { } allOperands
                    ? new OutputExpression.All(allOperands)
                    : null;

            case OutputExpressionDescription.Any any:
                return ToOperands(any.Operands, rule, scope, nodeLabel, errors) is { } anyOperands
                    ? new OutputExpression.Any(anyOperands)
                    : null;

            case OutputExpressionDescription.Negation not:
                return ToOutputExpression(not.Operand, rule, scope, nodeLabel, errors) is { } operand
                    ? new OutputExpression.Negation(operand)
                    : null;

            case OutputExpressionDescription.Port port:
                ErrorOr<PortName> name = PortName.Create(port.Name);
                if (name.IsError)
                {
                    errors.Add(scope.Node(nodeLabel,
                        $"输出校验规则 {rule} 的端口名 {port.Name} 不能为空或含 @。"));
                    return null;
                }

                return new OutputExpression.Port(name.Value, ToTriggerState(port.State));

            case OutputExpressionDescription.Count count:
                return ToOperands(count.Operands, rule, scope, nodeLabel, errors) is { } countOperands
                    ? new OutputExpression.Count(countOperands, ToComparison(count.Comparison), count.Value)
                    : null;

            default:
                throw new InvalidOperationException($"不认识的输出校验表达式描述 {expression.GetType().Name}。");
        }
    }

    /// <summary>把子表达式表逐项转成模型，任一项失败时整条表达式作废。</summary>
    private static List<OutputExpression>? ToOperands(
        IReadOnlyList<OutputExpressionDescription> operands,
        string rule,
        NodeScope scope,
        string nodeLabel,
        List<Error> errors)
    {
        int before = errors.Count;
        List<OutputExpression> result = [];
        foreach (OutputExpressionDescription operand in operands)
        {
            if (ToOutputExpression(operand, rule, scope, nodeLabel, errors) is { } mapped)
            {
                result.Add(mapped);
            }
        }

        return errors.Count > before ? null : result;
    }

    private static TriggerState ToTriggerState(TriggerStateDescription state) => state switch
    {
        TriggerStateDescription.Fired => TriggerState.Fired,
        TriggerStateDescription.Unfired => TriggerState.Unfired,
        _ => throw new InvalidOperationException($"不认识的触发状态描述取值 {state}。"),
    };

    private static OutputComparison ToComparison(OutputComparisonDescription comparison) => comparison switch
    {
        OutputComparisonDescription.AtLeast => OutputComparison.AtLeast,
        OutputComparisonDescription.AtMost => OutputComparison.AtMost,
        OutputComparisonDescription.Exactly => OutputComparison.Exactly,
        _ => throw new InvalidOperationException($"不认识的比较词描述取值 {comparison}。"),
    };

    private static ErrorOr<IReadOnlyList<FromGroup>> ToFrom(
        IReadOnlyList<FromGroupDescription> entries,
        NodeScope scope,
        string nodeLabel)
    {
        if (entries.Count == 0)
        {
            return Array.Empty<FromGroup>();
        }

        List<FromGroup> result = [];
        List<Error> errors = [];
        foreach (FromGroupDescription entry in entries)
        {
            List<FromLink> links = [];
            foreach (FromLinkDescription link in entry.Links)
            {
                ErrorOr<PortName> input = PortName.Create(link.Input);
                if (input.IsError)
                {
                    errors.AddRange(input.ErrorsOrEmptyList.Select(error => scope.At(nodeLabel, error)));
                    continue;
                }

                ErrorOr<PortRef> reference = ParsePortRef(link.Ref);
                if (reference.IsError)
                {
                    errors.AddRange(reference.ErrorsOrEmptyList.Select(error => scope.At(nodeLabel, error)));
                    continue;
                }

                links.Add(new FromLink(
                    input.Value,
                    reference.Value,
                    ToTriggerCondition(link.Condition)));
            }

            if (links.Count == 0)
            {
                errors.Add(scope.Node(nodeLabel, "From 的组至少要有一条连接。"));
                continue;
            }

            result.Add(new FromGroup(links));
        }

        return errors.Count > 0 ? errors : result;
    }

    private static ErrorOr<PortRef> ParsePortRef(string text)
    {
        if (text.StartsWith('@'))
        {
            ErrorOr<PortName> bound = PortName.Create(text[1..]);
            return bound.IsError ? bound.ErrorsOrEmptyList : PortRef.Bound(bound.Value);
        }

        int at = text.IndexOf('@');
        if (at > 0 && at < text.Length - 1)
        {
            ErrorOr<PortName> port = PortName.Create(text[(at + 1)..]);
            if (port.IsError)
            {
                return port.ErrorsOrEmptyList;
            }

            return PortRef.Named(new NodeLabel(text[..at]), port.Value);
        }

        return Error.Validation(FlowErrorCodes.FlowEntry, $"端口引用 {text} 缺少 @，必须写 来源@端口 或 @端口。");
    }

    /// <summary>把容器转发表转成模型枚举，端口名不合法时给出作用域错误。</summary>
    private static ErrorOr<IReadOnlyDictionary<PortName, ForwardMode>> ToForwarding(
        IReadOnlyDictionary<string, ForwardModeDescription>? entries,
        NodeScope scope,
        string label)
    {
        if (entries is not { Count: > 0 })
        {
            return new Dictionary<PortName, ForwardMode>();
        }

        Dictionary<PortName, ForwardMode> result = [];
        List<Error> errors = [];
        foreach ((string name, ForwardModeDescription description) in entries)
        {
            ErrorOr<PortName> port = PortName.Create(name);
            if (port.IsError)
            {
                errors.Add(scope.Node(label, port.Errors[0].Description));
                continue;
            }

            result[port.Value] = description switch
            {
                ForwardModeDescription.Constant => ForwardMode.Constant,
                ForwardModeDescription.Signal => ForwardMode.Signal,
                _ => throw new InvalidOperationException($"不认识的转发方式描述取值 {description}。"),
            };
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return result;
    }

    /// <summary>容器转发表：显式条目优先，未写条目按容器自身接线推断；绑定提供值的输入按 Constant，From 接线的输入按 Signal。</summary>
    private static Dictionary<PortName, ForwardMode> MergeForwarding(
        IReadOnlyList<InputPort> inputs,
        NodeDefinitionDescription document)
    {
        bool wired = document.Bindings is { Count: > 0 } || document.From is { Count: > 0 };
        HashSet<string> memberBindings = [.. (document.Nodes ?? [])
            .SelectMany(node => node.Bindings?.Values ?? [])
            .Where(reference => reference.StartsWith('@'))
            .Select(reference => reference[1..])];
        HashSet<string> memberFrom = [.. (document.Nodes ?? [])
            .SelectMany(node => node.From.SelectMany(group => group.Links))
            .Select(link => link.Ref)
            .Where(reference => reference.StartsWith('@'))
            .Select(reference => reference[1..])];
        return inputs
            .GroupBy(input => input.Name)
            .ToDictionary(
                group => group.Key,
                group => ResolveForwarding(group.Last(), document, wired, memberBindings, memberFrom));
    }

    private static ForwardMode ResolveForwarding(
        InputPort input,
        NodeDefinitionDescription document,
        bool wired,
        HashSet<string> memberBindings,
        HashSet<string> memberFrom)
    {
        if (document.Forwarding?.TryGetValue(input.Name.Value, out ForwardModeDescription declared) == true)
        {
            return declared == ForwardModeDescription.Constant ? ForwardMode.Constant : ForwardMode.Signal;
        }

        if (wired)
        {
            return document.Bindings?.ContainsKey(input.Name.Value) == true
                ? ForwardMode.Constant
                : ForwardMode.Signal;
        }

        if (memberBindings.Contains(input.Name.Value))
        {
            return ForwardMode.Constant;
        }

        return memberFrom.Contains(input.Name.Value) ? ForwardMode.Signal : ForwardMode.Constant;
    }

    /// <summary>把输入绑定转成模型，键与引用的端口名或引用写法不合法时按节点作用域报错。</summary>
    private static ErrorOr<Dictionary<PortName, PortRef>?> ToBindings(
        IReadOnlyDictionary<string, string>? bindings,
        NodeScope scope,
        string nodeLabel)
    {
        if (bindings is not { Count: > 0 })
        {
            return (Dictionary<PortName, PortRef>?)null;
        }

        Dictionary<PortName, PortRef> result = [];
        List<Error> errors = [];
        foreach ((string key, string value) in bindings)
        {
            ErrorOr<PortName> port = PortName.Create(key);
            if (port.IsError)
            {
                errors.AddRange(port.ErrorsOrEmptyList.Select(error => scope.At(nodeLabel, error)));
                continue;
            }

            ErrorOr<PortRef> parsed = ParsePortRef(value);
            if (parsed.IsError)
            {
                errors.AddRange(parsed.ErrorsOrEmptyList.Select(error => scope.At(nodeLabel, error)));
                continue;
            }

            result[port.Value] = parsed.Value;
        }

        return errors.Count > 0 ? errors : result;
    }

    private static PortMode? ToPortMode(PortModeDescription? mode) => mode switch
    {
        null => null,
        PortModeDescription.Plain => PortMode.Plain,
        PortModeDescription.Trigger => PortMode.Trigger,
        PortModeDescription.Constant => PortMode.Constant,
        _ => throw new InvalidOperationException($"不认识的端口模式描述取值 {mode}。"),
    };

    private static TriggerCondition ToTriggerCondition(TriggerConditionDescription? condition) => condition switch
    {
        null or TriggerConditionDescription.Positive => TriggerCondition.Positive,
        TriggerConditionDescription.Negative => TriggerCondition.Negative,
        _ => throw new InvalidOperationException($"不认识的触发条件描述取值 {condition}。"),
    };

    private static NodeEmission? ToEmission(NodeEmissionDescription? emission) => emission switch
    {
        null => null,
        NodeEmissionDescription.Repeated => NodeEmission.Repeated,
        NodeEmissionDescription.Once => NodeEmission.Once,
        _ => throw new InvalidOperationException($"不认识的产出模式描述取值 {emission}。"),
    };

    private static string? ToDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
