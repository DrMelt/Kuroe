using System.Text.Json;
using Kuroe.FlowDescription.Description.Shared;

namespace Kuroe.FlowDescription.Json.Files;

/// <summary>流程描述到文件形状的写出：只映射字段，不依赖模型与类型目录。</summary>
static class FlowFileWriter
{
    /// <summary>把节点定义写成节点库文件形状。</summary>
    public static NodeFileDto WriteNodes(IReadOnlyList<NodeDefinitionDescription> nodes) => new()
    {
        Nodes = [.. nodes.Select(WriteDefinition)],
    };

    /// <summary>把流程描述写成流程文件形状。</summary>
    public static FlowFileDto WriteFlows(IReadOnlyList<FlowEntry> flows) => new()
    {
        Flows = [.. flows.Select(WriteFlow)],
    };

    private static FlowDto WriteFlow(FlowEntry flow) => new()
    {
        Name = flow.Name,
        Description = flow.Description,
        Ports = WritePorts(flow.StartPorts),
        Root = flow.Root is null ? null : WriteNode(flow.Root),
    };

    private static NodeDto WriteNode(NodeDescription node) => node switch
    {
        NodeReferenceDescription reference => WriteReference(reference),
        NodeDefinitionDescription definition => WriteDefinition(definition),
        _ => throw new InvalidOperationException($"不认识的节点描述 {node.GetType().Name}。"),
    };

    private static NodeDto WriteDefinition(NodeDefinitionDescription node) => new()
    {
        Name = node.Name,
        Kind = node.Kind,
        Inputs = WriteInputs(node.Inputs),
        Outputs = WritePorts(node.Outputs),
        Publish = WritePublish(node.Publish),
        From = WriteFrom(node.From),
        Forwarding = WriteForwarding(node.Forwarding) ?? WriteForwarding(InferForwarding(node)),
        MaxExecutions = node.MaxExecutions,
        Bindings = WriteBindings(node.Bindings),
        Emission = node.Emission?.ToString(),
        OutputValidation = OutputValidationWriter.Write(node.OutputValidation),
        Nodes = node.Nodes is { Count: > 0 } children ? [.. children.Select(WriteNode)] : null,
        Parameters = WriteParameters(node.Parameters.Values),
    };

    private static NodeDto WriteReference(NodeReferenceDescription node) => new()
    {
        Label = node.Label,
        Use = node.Use,
        From = WriteFrom(node.From),
        MaxExecutions = node.MaxExecutions,
        Bindings = WriteBindings(node.Bindings),
        Emission = node.Emission?.ToString(),
    };

    private static List<JsonElement>? WritePorts(IReadOnlyList<PortDescription> ports)
    {
        if (ports.Count == 0)
        {
            return null;
        }

        return
        [
            .. ports.Select(port => JsonSerializer.SerializeToElement(
                new PortEntryDto
                {
                    Name = port.Name,
                    Type = port.Type,
                    Mode = port.Mode?.ToString(),
                    Description = port.Description,
                    Value = port.Value,
                    Default = port.Default,
                },
                FlowJson.Default.PortEntryDto)),
        ];
    }

    /// <summary>写容器发布配置，只写非空项。</summary>
    private static PublishDto? WritePublish(PublishDescription? publish)
    {
        if (publish is null)
        {
            return null;
        }

        PublishDto dto = new() { Trigger = publish.Trigger };
        if (publish.Sources is { Count: > 0 } sources)
        {
            dto.Sources = sources.ToDictionary(entry => entry.Key, entry => entry.Value);
        }

        return dto;
    }

    private static List<JsonElement>? WriteInputs(IReadOnlyList<InputPortDescription> inputs)
    {
        if (inputs.Count == 0)
        {
            return null;
        }

        return
        [
            .. inputs.Select(input => JsonSerializer.SerializeToElement(
                new PortEntryDto
                {
                    Name = input.Name,
                    Type = input.Type,
                    Description = input.Description,
                    Default = input.Default,
                    Optional = input.Optional ? true : null,
                },
                FlowJson.Default.PortEntryDto)),
        ];
    }

    private static List<JsonElement>? WriteFrom(IReadOnlyList<FromGroupDescription> groups)
    {
        if (groups.Count == 0)
        {
            return null;
        }

        return
        [
            .. groups.Select(group => JsonSerializer.SerializeToElement(
                group.Links.ToDictionary(link => link.Input, WriteFromSource),
                FlowJson.Default.DictionaryStringJsonElement)),
        ];
    }

    /// <summary>写一条 <see cref="NodeDto.From"/> 来源：正向条件写引用文本，翻转条件写带 Ref 与 Condition 的对象。</summary>
    private static JsonElement WriteFromSource(FromLinkDescription link) =>
        link.Condition switch
        {
            null or TriggerConditionDescription.Positive => JsonSerializer.SerializeToElement(link.Ref, FlowJson.Default.String),
            { } condition => JsonSerializer.SerializeToElement(
                new BindingEntryDto { Ref = link.Ref, Condition = condition.ToString() },
                FlowJson.Default.BindingEntryDto),
        };

    /// <summary>按容器输入与成员接线推断转发方式，只用于容器；执行节点返回空。</summary>
    private static Dictionary<string, ForwardModeDescription>? InferForwarding(NodeDefinitionDescription node)
    {
        if (node.Inputs.Count == 0 || node.Nodes is not { Count: > 0 } members)
        {
            return null;
        }

        HashSet<string> bound = [.. members
            .SelectMany(member => member.Bindings?.Values ?? [])
            .Where(reference => reference.StartsWith('@'))
            .Select(reference => reference[1..])];
        HashSet<string> linked = [.. members
            .SelectMany(member => member.From.SelectMany(group => group.Links))
            .Select(link => link.Ref)
            .Where(reference => reference.StartsWith('@'))
            .Select(reference => reference[1..])];
        bool wired = node.Bindings is { Count: > 0 } || node.From.Count > 0;
        Dictionary<string, ForwardModeDescription> result = [];
        foreach (string name in node.Inputs
            .Select(input => input.Name)
            .Where(name => node.Forwarding?.ContainsKey(name) != true))
        {
            ForwardModeDescription mode;
            if (wired)
            {
                mode = node.Bindings?.ContainsKey(name) == true
                    ? ForwardModeDescription.Constant
                    : ForwardModeDescription.Signal;
            }
            else if (bound.Contains(name))
            {
                mode = ForwardModeDescription.Constant;
            }
            else if (linked.Contains(name))
            {
                mode = ForwardModeDescription.Signal;
            }
            else
            {
                mode = ForwardModeDescription.Constant;
            }

            result[name] = mode;
        }

        return result.Count > 0 ? result : null;
    }

    /// <summary>写容器转发表：只写非空条目，值按枚举名。</summary>
    private static Dictionary<string, string>? WriteForwarding(
        IReadOnlyDictionary<string, ForwardModeDescription>? forwarding) =>
        forwarding is { Count: > 0 }
            ? forwarding.ToDictionary(entry => entry.Key, entry => entry.Value.ToString())
            : null;

    private static Dictionary<string, JsonElement>? WriteBindings(IReadOnlyDictionary<string, string>? bindings) =>
        bindings is { Count: > 0 }
            ? bindings.ToDictionary(
                entry => entry.Key,
                entry => JsonSerializer.SerializeToElement(entry.Value, FlowJson.Default.String))
            : null;

    /// <summary>写参数段：只按值形态拼出 JSON 对象，字段名与含义保持原样。</summary>
    private static JsonElement? WriteParameters(IReadOnlyDictionary<string, FlowValue> parameters)
    {
        if (parameters.Count == 0)
        {
            return null;
        }

        return ToElement(new FlowValue.Object(parameters));
    }

    private static JsonElement ToElement(FlowValue value)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            WriteValue(writer, value);
        }

        using JsonDocument document = JsonDocument.Parse(stream.ToArray());

        return document.RootElement.Clone();
    }

    private static void WriteValue(Utf8JsonWriter writer, FlowValue value)
    {
        switch (value)
        {
            case FlowValue.Text text:
                writer.WriteStringValue(text.Value);
                break;

            case FlowValue.Number number:
                writer.WriteRawValue(number.Raw);
                break;

            case FlowValue.Boolean boolean:
                writer.WriteBooleanValue(boolean.Value);
                break;

            case FlowValue.Null:
                writer.WriteNullValue();
                break;

            case FlowValue.Array array:
                writer.WriteStartArray();
                foreach (FlowValue item in array.Items)
                {
                    WriteValue(writer, item);
                }

                writer.WriteEndArray();
                break;

            case FlowValue.Object obj:
                writer.WriteStartObject();
                foreach ((string name, FlowValue member) in obj.Members)
                {
                    writer.WritePropertyName(name);
                    WriteValue(writer, member);
                }

                writer.WriteEndObject();
                break;
        }
    }
}
