using System.Text.Json;
using System.Text.Json.Nodes;
using Kuroe.FlowDescription.Description.Contract;

namespace Kuroe.TestSupport;

/// <summary>测试夹具的 Llm 默认字段：没有写模型端口与上下文输入时补成可装配的取值。</summary>
public static class LlmTestDefaults
{
    private const string ModelName = "Model";
    private const string PromptInputsName = "PromptInputs";
    private const string ContextInputsName = "ContextInputs";
    private const string ContextOutputName = "ContextOutput";
    private const string ModelPort = "MODEL_NAME";

    /// <summary>给描述对象里的 Llm 节点补默认字段。</summary>
    public static FlowDescriptionSet Apply(FlowDescriptionSet document) =>
        new(
            [.. document.Nodes.Select(ApplyDefinition)],
            [.. document.Flows.Select(flow => flow with
            {
                Root = flow.Root is null ? null : Apply(flow.Root),
            })]);

    /// <summary>给 JSON 夹具里的 Llm 节点补默认字段。</summary>
    public static string ApplyJson(string json)
    {
        JsonNode? root = JsonNode.Parse(json);
        if (root is null)
        {
            return json;
        }

        Fill(root);

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static NodeDescription Apply(NodeDescription node) =>
        node is NodeDefinitionDescription definition ? ApplyDefinition(definition) : node;

    private static NodeDefinitionDescription ApplyDefinition(NodeDefinitionDescription definition)
    {
        NodeParameters parameters = Parameters(definition.Kind, definition.Parameters);
        IReadOnlyList<InputPortDescription> inputs = definition.Inputs;
        if (definition.Kind == "Llm"
            && ModelPortOf(parameters) is { } model
            && inputs.All(input => input.Name != model))
        {
            inputs = [.. inputs, new InputPortDescription(model, "Text")];
        }

        if (definition.Kind == "Llm")
        {
            Dictionary<string, FlowValue> values = new(parameters.Values);
            IReadOnlyList<string> contextInputs =
            [
                .. inputs
                    .Where(input => string.Equals(input.Type, "Context", StringComparison.Ordinal))
                    .Select(input => input.Name),
            ];
            if (contextInputs.Count > 0)
            {
                values.TryAdd(
                    ContextInputsName,
                    new FlowValue.Array([.. contextInputs.Select(name => new FlowValue.Text(name))]));
            }

            if (definition.Outputs.FirstOrDefault(output =>
                    string.Equals(output.Type, "Context", StringComparison.Ordinal)) is { } contextOutput)
            {
                values.TryAdd(ContextOutputName, new FlowValue.Text(contextOutput.Name));
            }

            parameters = new NodeParameters(values);
        }

        return definition with
        {
            Parameters = parameters,
            Inputs = inputs,
            Nodes = definition.Nodes?.Select(Apply).ToList(),
        };
    }

    private static NodeParameters Parameters(string kind, NodeParameters parameters)
    {
        if (kind != "Llm")
        {
            return parameters;
        }

        Dictionary<string, FlowValue> values = new(parameters.Values);
        values.TryAdd(ModelName, new FlowValue.Text(ModelPort));
        values.TryAdd(PromptInputsName, new FlowValue.Array([]));

        return new NodeParameters(values);
    }

    private static string? ModelPortOf(NodeParameters parameters) =>
        parameters.Values.GetValueOrDefault(ModelName) is FlowValue.Text model ? model.Value : null;

    private static IReadOnlyList<string> ContextInputs(JsonObject map) =>
        map["Inputs"] is JsonArray inputs
            ?
            [
                .. inputs
                    .OfType<JsonObject>()
                    .Where(input => string.Equals(
                        input["Type"]?.GetValue<string>(),
                        "Context",
                        StringComparison.Ordinal))
                    .Select(input => input["Name"]?.GetValue<string>())
                    .OfType<string>(),
            ]
            : [];

    private static string? ContextOutput(JsonObject map) =>
        map["Outputs"] is JsonArray outputs
            ? outputs
                .OfType<JsonObject>()
                .Where(output => string.Equals(
                    output["Type"]?.GetValue<string>(),
                    "Context",
                    StringComparison.Ordinal))
                .Select(output => output["Name"]?.GetValue<string>())
                .OfType<string>()
                .FirstOrDefault()
            : null;

    private static void Fill(JsonNode node)
    {
        if (node is JsonObject map)
        {
            bool isLlm = map["Kind"] is JsonValue kind
                && kind.TryGetValue(out string? value)
                && value == "Llm";
            if (isLlm)
            {
                if (!map.ContainsKey("Parameters"))
                {
                    map["Parameters"] = new JsonObject();
                }

                if (map["Parameters"] is JsonObject parameters)
                {
                    parameters.TryAdd(ModelName, ModelPort);
                    parameters.TryAdd(PromptInputsName, new JsonArray());
                    string? contextOutput = ContextOutput(map);
                    if (contextOutput is not null)
                    {
                        parameters.TryAdd(ContextOutputName, contextOutput);
                    }

                    IReadOnlyList<string> contextInputs = ContextInputs(map);
                    if (contextInputs.Count > 0 && !parameters.ContainsKey(ContextInputsName))
                    {
                        parameters[ContextInputsName] = new JsonArray(
                            [.. contextInputs.Select(name => (JsonNode)JsonValue.Create(name))]);
                    }

                    if (parameters[ModelName] is JsonValue model
                        && model.TryGetValue(out string? modelPort)
                        && (map["Inputs"] is not JsonArray inputs
                            || inputs.All(input => input?["Name"]?.GetValue<string>() != modelPort)))
                    {
                        if (map["Inputs"] is not JsonArray existing)
                        {
                            existing = [];
                            map["Inputs"] = existing;
                        }

                        existing.Add(new JsonObject
                        {
                            ["Name"] = modelPort,
                            ["Type"] = "Text",
                        });
                    }
                }
            }

            foreach ((_, JsonNode? child) in map)
            {
                if (child is not null)
                {
                    Fill(child);
                }
            }

            return;
        }

        if (node is JsonArray items)
        {
            foreach (JsonNode item in items.OfType<JsonNode>())
            {
                Fill(item);
            }
        }
    }
}