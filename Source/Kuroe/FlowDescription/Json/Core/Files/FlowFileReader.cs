using System.Text.Json;
using ErrorOr;
using Kuroe.FlowDescription.Description.Shared;
using Kuroe.FlowDescription.Description.Shared.Reporting;

namespace Kuroe.FlowDescription.Json.Files;

/// <summary>文件形状到流程描述的绑定：只判断格式与字段归属，不构造模型。
/// 文件层只认结构字段与参数段的对象形状，参数段里的键与取值由节点类型解释。</summary>
static class FlowFileReader
{
    /// <summary>把节点库文件形状转成节点定义，错误逐条收集。</summary>
    public static ErrorOr<IReadOnlyList<NodeDefinitionDescription>> ReadNodes(NodeFileDto file)
    {
        List<Error> errors = [];
        List<NodeDefinitionDescription> nodes = [];
        foreach (NodeDto dto in file.Nodes)
        {
            List<Error> nodeErrors = [];
            ErrorOr<NodeDefinitionDescription> node = ReadDefinition(dto, NodeScope.Library, nodeErrors);
            if (node.IsSuccess && nodeErrors.Count == 0)
            {
                nodes.Add(node.Value);
            }
            else
            {
                errors.AddRange(nodeErrors);
            }
        }

        return errors.Count > 0 ? errors : nodes;
    }

    /// <summary>把流程文件形状转成流程描述，错误逐条收集。</summary>
    public static ErrorOr<IReadOnlyList<FlowEntry>> ReadFlows(FlowFileDto file)
    {
        List<Error> errors = [];
        List<FlowEntry> flows = [];
        foreach (FlowDto dto in file.Flows)
        {
            List<Error> flowErrors = [];
            ErrorOr<FlowEntry> flow = ReadFlow(dto, flowErrors);
            if (flow.IsSuccess && flowErrors.Count == 0)
            {
                flows.Add(flow.Value);
            }
            else
            {
                errors.AddRange(flowErrors);
            }
        }

        return errors.Count > 0 ? errors : flows;
    }

    private static ErrorOr<FlowEntry> ReadFlow(FlowDto dto, List<Error> errors)
    {
        string name = dto.Name?.Trim() ?? string.Empty;
        NodeScope scope = NodeScope.Flow(name);

        ErrorOr<IReadOnlyList<PortDescription>> ports = ReadPorts(dto.Ports, scope, name, allowDefault: true);
        if (ports.IsError)
        {
            errors.AddRange(ports.ErrorsOrEmptyList);
            return errors;
        }

        NodeDescription? root = null;
        if (dto.Root is { } rootNode)
        {
            ErrorOr<NodeDescription> parsed = ReadNode(rootNode, scope, errors);
            if (parsed.IsSuccess)
            {
                root = parsed.Value;
            }
        }

        return errors.Count > 0
            ? errors
            : new FlowEntry(name, dto.Description, ports.Value, root);
    }

    private static ErrorOr<NodeDescription> ReadNode(NodeDto dto, NodeScope scope, List<Error> errors)
    {
        if (dto.Use is { Length: > 0 })
        {
            ErrorOr<NodeReferenceDescription> reference = ReadReference(dto, scope, errors);

            return reference.IsError ? reference.ErrorsOrEmptyList : reference.Value;
        }

        ErrorOr<NodeDefinitionDescription> definition = ReadDefinition(dto, scope, errors);

        return definition.IsError ? definition.ErrorsOrEmptyList : definition.Value;
    }

    private static ErrorOr<NodeDefinitionDescription> ReadDefinition(NodeDto dto, NodeScope scope, List<Error> errors)
    {
        string label = dto.Name ?? string.Empty;
        List<Error> nodeErrors = [];
        if (dto.Use is { Length: > 0 })
        {
            nodeErrors.Add(scope.Node(label, "定义条目不能是引用。"));
            errors.AddRange(nodeErrors);

            return nodeErrors;
        }

        if (dto.Label is not null)
        {
            nodeErrors.Add(scope.Node(dto.Label, "定义条目写节点名 Name，Label 只属于被使用的节点。"));
            errors.AddRange(nodeErrors);

            return nodeErrors;
        }

        ReportUnrecognized(dto, scope, label, nodeErrors);

        ErrorOr<IReadOnlyList<InputPortDescription>> inputs = ReadInputs(dto.Inputs, scope, label);
        if (inputs.IsError)
        {
            nodeErrors.AddRange(inputs.ErrorsOrEmptyList);
        }

        ErrorOr<IReadOnlyList<PortDescription>> outputs = ReadPorts(dto.Outputs, scope, label);
        if (outputs.IsError)
        {
            nodeErrors.AddRange(outputs.ErrorsOrEmptyList);
        }

        ErrorOr<Dictionary<string, string>?> bindings = ReadBindings(dto.Bindings, scope, label);
        if (bindings.IsError)
        {
            nodeErrors.AddRange(bindings.ErrorsOrEmptyList);
        }

        ErrorOr<IReadOnlyList<FromGroupDescription>> from = ReadFrom(dto.From, scope, label);
        if (from.IsError)
        {
            nodeErrors.AddRange(from.ErrorsOrEmptyList);
        }

        ErrorOr<IReadOnlyDictionary<string, ForwardModeDescription>> forwarding =
            ReadForwarding(dto.Forwarding, scope, label);
        if (forwarding.IsError)
        {
            nodeErrors.AddRange(forwarding.ErrorsOrEmptyList);
        }

        NodeEmissionDescription? emission = ReadEmission(dto, scope, label, nodeErrors);
        IReadOnlyDictionary<string, FlowValue>? parameters = ReadParameters(dto.Parameters, scope, label, nodeErrors);

        List<NodeDescription>? children = null;
        if (dto.Nodes is { Count: > 0 } childDtos)
        {
            children = [];
            foreach (NodeDto child in childDtos)
            {
                ErrorOr<NodeDescription> parsed = ReadNode(child, scope, nodeErrors);
                if (parsed.IsSuccess)
                {
                    children.Add(parsed.Value);
                }
            }
        }

        if (nodeErrors.Count > 0)
        {
            errors.AddRange(nodeErrors);

            return nodeErrors;
        }

        return new NodeDefinitionDescription
        {
            Name = label,
            Kind = dto.Kind ?? string.Empty,
            Inputs = inputs.Value,
            Outputs = outputs.Value,
            Bindings = bindings.Value,
            Nodes = children,
            Parameters = parameters is null ? NodeParameters.Empty : new NodeParameters(parameters),
            From = from.Value,
            Forwarding = forwarding.Value,
            Emission = emission,
            MaxExecutions = dto.MaxExecutions,
            Publish = ReadPublish(dto.Publish, scope, label, nodeErrors),
        };
    }

    private static ErrorOr<NodeReferenceDescription> ReadReference(NodeDto dto, NodeScope scope, List<Error> errors)
    {
        string label = dto.Label ?? string.Empty;
        List<Error> referenceErrors = [];
        if (dto.Name is not null)
        {
            referenceErrors.Add(scope.Node(dto.Name, "被使用的节点写 Label 区分，不写 Name。"));
            errors.AddRange(referenceErrors);

            return referenceErrors;
        }

        if (string.IsNullOrWhiteSpace(dto.Label))
        {
            referenceErrors.Add(scope.Node(dto.Use ?? string.Empty, "被使用的节点必须写 Label，它是节点在图里的标识段。"));
            errors.AddRange(referenceErrors);

            return referenceErrors;
        }

        if (dto.Kind is not null)
        {
            referenceErrors.Add(scope.Node(label, "引用节点的类型由被引用的库定义决定，不写 Kind。"));
        }

        if (dto.Nodes is { Count: > 0 })
        {
            referenceErrors.Add(scope.Node(label, "引用成员不能同时声明子节点。"));
        }

        if (dto.Parameters is { } parameters && parameters.ValueKind != JsonValueKind.Null)
        {
            referenceErrors.Add(scope.Node(label, "引用节点的类型参数由被引用的库定义决定，不写 Parameters。"));
        }

        ReportUnrecognized(dto, scope, label, referenceErrors);

        if (dto.Inputs is { Count: > 0 })
        {
            referenceErrors.Add(scope.Node(label, "引用节点不能声明输入端口，端口声明属于被引用的定义。"));
        }

        if (dto.Forwarding is { Count: > 0 })
        {
            referenceErrors.Add(scope.Node(label, "引用节点不能声明转发方式，转发方式属于容器的定义。"));
        }

        if (dto.Outputs is { Count: > 0 })
        {
            referenceErrors.Add(scope.Node(label, "引用节点不能声明输出端口。"));
        }

        if (dto.Publish is not null)
        {
            referenceErrors.Add(scope.Node(label, "引用节点不能声明发布配置，发布配置属于容器定义。"));
        }

        ErrorOr<Dictionary<string, string>?> bindings = ReadBindings(dto.Bindings, scope, label);
        if (bindings.IsError)
        {
            referenceErrors.AddRange(bindings.ErrorsOrEmptyList);
        }

        ErrorOr<IReadOnlyList<FromGroupDescription>> from = ReadFrom(dto.From, scope, label);
        if (from.IsError)
        {
            referenceErrors.AddRange(from.ErrorsOrEmptyList);
        }

        NodeEmissionDescription? emission = ReadEmission(dto, scope, label, referenceErrors);

        if (referenceErrors.Count > 0)
        {
            errors.AddRange(referenceErrors);

            return referenceErrors;
        }

        return new NodeReferenceDescription
        {
            Label = label,
            Use = dto.Use ?? string.Empty,
            Bindings = bindings.Value,
            From = from.Value,
            Emission = emission,
            MaxExecutions = dto.MaxExecutions,
        };
    }

    /// <summary>节点对象上不属于结构字段的键：类型专属字段只能写在参数段里，写在节点对象上是位置错误。</summary>
    private static void ReportUnrecognized(NodeDto dto, NodeScope scope, string label, List<Error> errors)
    {
        if (dto.Unrecognized is not { Count: > 0 } unrecognized)
        {
            return;
        }

        foreach (string key in unrecognized.Keys)
        {
            errors.Add(scope.Node(label, $"字段 {key} 不是节点结构字段，类型专属字段写在 Parameters 对象里。"));
        }
    }

    private static NodeEmissionDescription? ReadEmission(NodeDto dto, NodeScope scope, string label, List<Error> errors)
    {
        if (dto.Emission is not { Length: > 0 } text)
        {
            return null;
        }

        if (TryParseName(text, out NodeEmissionDescription emission))
        {
            return emission;
        }

        errors.Add(scope.Node(label, "节点的 Emission 应为 Repeated 或 Once。"));
        return null;
    }

    private static ErrorOr<IReadOnlyList<PortDescription>> ReadPorts(
        List<JsonElement>? entries,
        NodeScope scope,
        string label,
        bool allowDefault = false)
    {
        if (entries is not { Count: > 0 })
        {
            return Array.Empty<PortDescription>();
        }

        List<PortDescription> result = [];
        List<Error> errors = [];
        string kind = allowDefault ? "开始端口" : "输出端口";
        foreach (JsonElement entry in entries)
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                errors.Add(scope.Node(label, $"{kind}条目必须是带 Name 的对象，类型写 Type，说明写 Description。"));
                continue;
            }

            string? name = null;
            string? type = null;
            PortModeDescription? mode = null;
            string? description = null;
            string? value = null;
            string? defaultValue = null;
            bool invalid = false;
            foreach (JsonProperty property in entry.EnumerateObject())
            {
                switch (property.Name.ToLowerInvariant())
                {
                    case "name":
                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            errors.Add(scope.Node(label, $"{kind}的 Name 键必须是端口名。"));
                            invalid = true;
                        }
                        else
                        {
                            name = property.Value.GetString();
                        }

                        break;

                    case "type":
                        if (!TryPortTypeName(property.Value, out string outputType))
                        {
                            errors.Add(scope.Node(label, $"{kind}的 Type 必须是端口类型名。"));
                            invalid = true;
                        }
                        else
                        {
                            type = outputType;
                        }

                        break;

                    case "description":
                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            errors.Add(scope.Node(label, $"{kind}的 Description 键必须是说明文本。"));
                            invalid = true;
                        }
                        else
                        {
                            description = property.Value.GetString();
                        }

                        break;

                    case "value":
                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            errors.Add(scope.Node(label, $"{kind}的 Value 键必须是文本。"));
                            invalid = true;
                        }
                        else
                        {
                            value = property.Value.GetString();
                        }

                        break;

                    case "mode":
                        if (!TryParseName(property.Value, out PortModeDescription parsedMode))
                        {
                            errors.Add(scope.Node(label, $"{kind}的 Mode 应为 Plain、Trigger 或 Constant。"));
                            invalid = true;
                        }
                        else
                        {
                            mode = parsedMode;
                        }

                        break;

                    case "default" when allowDefault:
                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            errors.Add(scope.Node(label, $"{kind}的 Default 键必须是文本。"));
                            invalid = true;
                        }
                        else
                        {
                            defaultValue = property.Value.GetString();
                        }

                        break;

                    default:
                        string keys = allowDefault
                            ? "Name、Type、Mode、Description、Value 与 Default"
                            : "Name、Type、Mode、Description 与 Value";
                        errors.Add(scope.Node(label, $"{kind}不认识键 {property.Name}，条目写 {keys}。"));
                        invalid = true;
                        break;
                }
            }

            if (!invalid)
            {
                result.Add(new PortDescription(name ?? string.Empty, type, mode, description, value, defaultValue));
            }
        }

        return errors.Count > 0 ? errors : result;
    }

    /// <summary>读取容器发布配置：触发与输出来源都是引用文本，键与取值为空时报错。</summary>
    private static PublishDescription? ReadPublish(
        PublishDto? dto,
        NodeScope scope,
        string label,
        List<Error> errors)
    {
        if (dto is null)
        {
            return null;
        }

        List<Error> publishErrors = [];
        string? trigger = null;
        if (dto.Trigger is { } triggerText)
        {
            if (string.IsNullOrWhiteSpace(triggerText))
            {
                publishErrors.Add(scope.Node(label, "Publish.Trigger 不能为空白。"));
            }
            else
            {
                trigger = triggerText.Trim();
            }
        }

        Dictionary<string, string> sources = [];
        foreach ((string name, string reference) in dto.Sources ?? [])
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(reference))
            {
                publishErrors.Add(scope.Node(label, "Publish.Sources 的端口名与来源都不能为空白。"));
                continue;
            }

            if (!sources.TryAdd(name.Trim(), reference.Trim()))
            {
                publishErrors.Add(scope.Node(label, $"Publish.Sources 的端口 {name} 重复。"));
            }
        }

        if (publishErrors.Count > 0)
        {
            errors.AddRange(publishErrors);

            return null;
        }

        if (trigger is null && sources.Count == 0)
        {
            errors.Add(scope.Node(label, "Publish 至少要写 Trigger 或 Sources。"));

            return null;
        }

        return new PublishDescription(trigger, sources);
    }

    private static ErrorOr<IReadOnlyList<InputPortDescription>> ReadInputs(
        List<JsonElement>? entries,
        NodeScope scope,
        string label)
    {
        if (entries is not { Count: > 0 })
        {
            return Array.Empty<InputPortDescription>();
        }

        List<InputPortDescription> result = [];
        List<Error> errors = [];
        foreach (JsonElement entry in entries)
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                errors.Add(scope.Node(label, "输入端口条目必须是带 Name 的对象，类型写 Type，说明写 Description，默认值写 Default。"));
                continue;
            }

            string? name = null;
            string? type = null;
            string? description = null;
            string? defaultValue = null;
            bool? optional = null;
            bool invalid = false;
            foreach (JsonProperty property in entry.EnumerateObject())
            {
                switch (property.Name.ToLowerInvariant())
                {
                    case "name":
                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            errors.Add(scope.Node(label, "输入端口的 Name 键必须是端口名。"));
                            invalid = true;
                        }
                        else
                        {
                            name = property.Value.GetString();
                        }

                        break;

                    case "type":
                        if (!TryPortTypeName(property.Value, out string inputType))
                        {
                            errors.Add(scope.Node(label, "输入端口的 Type 必须是端口类型名。"));
                            invalid = true;
                        }
                        else
                        {
                            type = inputType;
                        }

                        break;

                    case "description":
                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            errors.Add(scope.Node(label, "输入端口的 Description 键必须是说明文本。"));
                            invalid = true;
                        }
                        else
                        {
                            description = property.Value.GetString();
                        }

                        break;

                    case "default":
                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            errors.Add(scope.Node(label, "输入端口的 Default 键必须是文本。"));
                            invalid = true;
                        }
                        else
                        {
                            defaultValue = property.Value.GetString();
                        }

                        break;

                    case "optional":
                        if (property.Value.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
                        {
                            errors.Add(scope.Node(label, "输入端口的 Optional 键必须是布尔值。"));
                            invalid = true;
                        }
                        else
                        {
                            optional = property.Value.GetBoolean();
                        }

                        break;

                    default:
                        errors.Add(scope.Node(label,
                            $"输入端口不认识键 {property.Name}，条目写 Name、Type、Description、Default 与 Optional。"));
                        invalid = true;
                        break;
                }
            }

            if (!invalid)
            {
                result.Add(new InputPortDescription(name ?? string.Empty, type, description, defaultValue, optional ?? false));
            }
        }

        return errors.Count > 0 ? errors : result;
    }

    /// <summary>读端口类型名：只要求是非空文本，类型是否可用由各装配器解释。</summary>
    private static bool TryPortTypeName(JsonElement element, out string type)
    {
        type = string.Empty;
        if (element.ValueKind != JsonValueKind.String || element.GetString() is not { } name)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        type = name;

        return true;
    }

    /// <summary>按名称解析枚举取值：只接受已定义的名称，数字与未定义名称都不接受。</summary>
    private static bool TryParseName<TEnum>(JsonElement element, out TEnum value) where TEnum : struct, Enum
    {
        value = default;

        return element.ValueKind == JsonValueKind.String && TryParseName(element.GetString(), out value);
    }

    /// <summary>按名称解析枚举取值：只接受已定义的名称，数字与未定义名称都不接受。</summary>
    private static bool TryParseName<TEnum>(string? text, out TEnum value) where TEnum : struct, Enum =>
        Enum.TryParse(text, ignoreCase: true, out value)
        && Enum.IsDefined(value)
        && text is not null
        && text.Equals(value.ToString(), StringComparison.OrdinalIgnoreCase);

    private static ErrorOr<Dictionary<string, string>?> ReadBindings(
        Dictionary<string, JsonElement>? entries,
        NodeScope scope,
        string label)
    {
        if (entries is not { Count: > 0 })
        {
            return (Dictionary<string, string>?)null;
        }

        Dictionary<string, string> bindings = [];
        List<Error> errors = [];
        foreach ((string name, JsonElement entry) in entries)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add(scope.Node(label, "输入端口名不能为空。"));
                continue;
            }

            if (entry.ValueKind != JsonValueKind.String)
            {
                errors.Add(scope.Node(label, "输入绑定的值只写引用文本，Condition 只写在 From。"));
                continue;
            }

            string reference = entry.GetString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(reference))
            {
                errors.Add(scope.Node(label, "输入绑定的来源引用不能为空。"));
                continue;
            }

            bindings[name.Trim()] = reference.Trim();
        }

        return errors.Count > 0 ? errors : bindings;
    }

    /// <summary>读容器转发表：键是输入端口名，值写 Constant 或 Signal。</summary>
    private static ErrorOr<IReadOnlyDictionary<string, ForwardModeDescription>> ReadForwarding(
        Dictionary<string, string>? entries,
        NodeScope scope,
        string label)
    {
        if (entries is not { Count: > 0 })
        {
            return new Dictionary<string, ForwardModeDescription>();
        }

        Dictionary<string, ForwardModeDescription> result = [];
        List<Error> errors = [];
        foreach ((string name, string text) in entries)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add(scope.Node(label, "转发方式的输入端口名不能为空。"));
                continue;
            }

            if (!TryParseName(text, out ForwardModeDescription mode))
            {
                errors.Add(scope.Node(label,
                    $"输入端口 {name} 的转发方式应为 Constant 或 Signal。"));
                continue;
            }

            if (!result.TryAdd(name.Trim(), mode))
            {
                errors.Add(scope.Node(label, $"输入端口 {name} 的转发方式重复。"));
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return result;
    }

    /// <summary>读一条 <see cref="NodeDto.From"/> 来源：字符串即引用文本，对象写 Ref 与可选 Condition。</summary>
    private static ErrorOr<(string Ref, TriggerConditionDescription? Condition)> ReadFromSource(
        JsonElement entry,
        NodeScope scope,
        string label)
    {
        if (entry.ValueKind == JsonValueKind.String)
        {
            return (entry.GetString() ?? string.Empty, null);
        }

        if (entry.ValueKind != JsonValueKind.Object)
        {
            return scope.Node(label, "From 连接的来源必须是引用文本，或带 Ref 与可选 Condition 的对象。");
        }

        string? reference = null;
        TriggerConditionDescription? condition = null;
        foreach (JsonProperty property in entry.EnumerateObject())
        {
            switch (property.Name.ToLowerInvariant())
            {
                case "ref" when property.Value.ValueKind == JsonValueKind.String:
                    reference = property.Value.GetString();
                    break;

                case "ref":
                    return scope.Node(label, "From 连接的 Ref 键必须是 来源@端口 或 @端口 引用。");

                case "condition":
                    {
                        if (!TryParseName(property.Value, out TriggerConditionDescription parsed))
                        {
                            return scope.Node(label, "From 连接的 Condition 应为 Positive 或 Negative。");
                        }

                        condition = parsed;
                        break;
                    }

                default:
                    return scope.Node(label, $"From 连接的来源对象不认识键 {property.Name}，只写 Ref 与 Condition。");
            }
        }

        if (reference is null)
        {
            return scope.Node(label, "From 连接的来源对象必须写 Ref 键。");
        }

        return (reference, condition);
    }

    private static ErrorOr<IReadOnlyList<FromGroupDescription>> ReadFrom(
        List<JsonElement>? entries,
        NodeScope scope,
        string label)
    {
        if (entries is not { Count: > 0 })
        {
            return Array.Empty<FromGroupDescription>();
        }

        List<FromGroupDescription> result = [];
        List<Error> errors = [];
        foreach (JsonElement entry in entries)
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                errors.Add(scope.Node(label, "From 的每个组必须是对象，键写输入端口名，值写来源。"));
                continue;
            }

            List<FromLinkDescription> links = [];
            foreach (JsonProperty property in entry.EnumerateObject())
            {
                ErrorOr<(string Ref, TriggerConditionDescription? Condition)> source =
                    ReadFromSource(property.Value, scope, label);
                if (source.IsError)
                {
                    errors.AddRange(source.ErrorsOrEmptyList);
                    continue;
                }

                links.Add(new FromLinkDescription(property.Name, source.Value.Ref, source.Value.Condition));
            }

            if (links.Count == 0)
            {
                errors.Add(scope.Node(label, "From 的组至少要有一条连接。"));
                continue;
            }

            result.Add(new FromGroupDescription(links));
        }

        return errors.Count > 0 ? errors : result;
    }

    /// <summary>读参数段：文件层只要求它是对象且键非空，键与取值属于节点类型。</summary>
    private static Dictionary<string, FlowValue>? ReadParameters(
        JsonElement? parameters,
        NodeScope scope,
        string label,
        List<Error> errors)
    {
        if (parameters is not { } element || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(scope.Node(label, "Parameters 必须是对象，键是节点类型声明的字段名。"));

            return null;
        }

        Dictionary<string, FlowValue> values = [];
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (string.IsNullOrWhiteSpace(property.Name))
            {
                errors.Add(scope.Node(label, "Parameters 的字段名不能为空。"));
                continue;
            }

            values[property.Name] = ToFlowValue(property.Value);
        }

        return values;
    }

    private static FlowValue ToFlowValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => new FlowValue.Text(element.ToString()),
        JsonValueKind.Number => new FlowValue.Number(element.GetRawText()),
        JsonValueKind.True => new FlowValue.Boolean(true),
        JsonValueKind.False => new FlowValue.Boolean(false),
        JsonValueKind.Null or JsonValueKind.Undefined => new FlowValue.Null(),
        JsonValueKind.Array => new FlowValue.Array([.. element.EnumerateArray().Select(ToFlowValue)]),
        JsonValueKind.Object => new FlowValue.Object(
            element.EnumerateObject().ToDictionary(property => property.Name, property => ToFlowValue(property.Value))),
        _ => new FlowValue.Null(),
    };
}
