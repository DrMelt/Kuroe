using System.Text.Json;
using System.Text.Json.Nodes;
using Kuroe.FlowDescription.Description.Shared;

namespace Kuroe.TestSupport;

/// <summary>测试夹具的流程默认声明：给依赖 From 的内联流程补出可选输入，模拟作者显式声明的写法。</summary>
public static class FlowTestDefaults
{
    private static readonly string[] InferredKinds = ["Llm", "Input", "Approval"];

    /// <summary>给描述对象里的 Llm、Input 与 Approval 节点补出 From 目标输入声明。</summary>
    public static FlowDescriptionSet EnsureFromInputs(FlowDescriptionSet document)
    {
        Dictionary<string, NodeDefinitionDescription> definitions =
            document.Nodes.ToDictionary(definition => definition.Name, StringComparer.Ordinal);
        Dictionary<string, HashSet<string>> referencedTargets = new(StringComparer.Ordinal);

        foreach (NodeDefinitionDescription definition in document.Nodes)
        {
            Collect(definition, definitions, referencedTargets);
        }

        foreach (FlowEntry flow in document.Flows.Where(flow => flow.Root is not null))
        {
            Collect(flow.Root!, definitions, referencedTargets);
        }

        List<NodeDefinitionDescription> nodes =
        [
            .. document.Nodes.Select(definition => TransformDefinition(definition, referencedTargets)),
        ];
        List<FlowEntry> flows =
        [
            .. document.Flows.Select(flow => flow with
            {
                Root = flow.Root is null ? null : TransformNode(flow.Root, referencedTargets),
            }),
        ];

        return new FlowDescriptionSet(nodes, flows);
    }

    private static bool IsInferredKind(string kind) =>
        InferredKinds.Contains(kind, StringComparer.Ordinal);

    private static void Collect(
        NodeDescription node,
        IReadOnlyDictionary<string, NodeDefinitionDescription> definitions,
        Dictionary<string, HashSet<string>> referencedTargets)
    {
        if (node is NodeReferenceDescription reference
            && definitions.TryGetValue(reference.Use, out NodeDefinitionDescription? definition)
            && IsInferredKind(definition.Kind))
        {
            if (!referencedTargets.TryGetValue(reference.Use, out HashSet<string>? targets))
            {
                targets = [];
                referencedTargets[reference.Use] = targets;
            }

            foreach (string input in Targets(reference.From))
            {
                targets.Add(input);
            }
        }

        if (node is NodeDefinitionDescription { Nodes: { } children })
        {
            foreach (NodeDescription child in children)
            {
                Collect(child, definitions, referencedTargets);
            }
        }
    }

    private static NodeDefinitionDescription TransformDefinition(
        NodeDefinitionDescription definition,
        IReadOnlyDictionary<string, HashSet<string>> referencedTargets) =>
        (NodeDefinitionDescription)TransformNode(definition, referencedTargets);

    private static NodeDescription TransformNode(
        NodeDescription node,
        IReadOnlyDictionary<string, HashSet<string>> referencedTargets)
    {
        if (node is not NodeDefinitionDescription definition)
        {
            return node;
        }

        IReadOnlyList<InputPortDescription> inputs = IsInferredKind(definition.Kind)
            ? AddInputs(
                definition.Inputs,
                Targets(definition.From).Concat(referencedTargets.GetValueOrDefault(definition.Name) ?? []))
            : definition.Inputs;

        return definition with
        {
            Inputs = inputs,
            Nodes = definition.Nodes?.Select(child => TransformNode(child, referencedTargets)).ToList(),
        };
    }

    private static IReadOnlyList<string> Targets(IReadOnlyList<FromGroupDescription> from) =>
    [
        .. from.SelectMany(group => group.Links).Select(link => link.Input),
    ];

    private static List<InputPortDescription> AddInputs(
        IReadOnlyList<InputPortDescription> inputs,
        IEnumerable<string> names)
    {
        HashSet<string> existing = [.. inputs.Select(input => input.Name)];
        List<InputPortDescription> result = [.. inputs];
        foreach (string name in names.Distinct().Where(name => existing.Add(name)))
        {
            result.Add(new InputPortDescription(name, "Text", Optional: true));
        }

        return result;
    }

    /// <summary>给 JSON 夹具里的 Llm、Input 与 Approval 节点补出 From 目标输入声明。</summary>
    public static string EnsureFromInputsJson(string json)
    {
        JsonNode? root = JsonNode.Parse(json);
        if (root is null)
        {
            return json;
        }

        Dictionary<string, JsonObject> definitions = Definitions(root);
        Fill(root, definitions);

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static Dictionary<string, JsonObject> Definitions(JsonNode root)
    {
        Dictionary<string, JsonObject> definitions = [];
        if (root is JsonObject map
            && map["Nodes"] is JsonArray nodes)
        {
            foreach (JsonObject definition in nodes.OfType<JsonObject>())
            {
                if (definition["Name"]?.GetValue<string>() is { } name)
                {
                    definitions[name] = definition;
                }
            }
        }

        return definitions;
    }

    private static void Fill(JsonNode node, IReadOnlyDictionary<string, JsonObject> definitions)
    {
        if (node is JsonObject map)
        {
            if (KindOf(map) is { } kind && InferredKinds.Contains(kind, StringComparer.Ordinal))
            {
                AddJsonInputs(map, map["From"]);
            }
            else if (map["Use"]?.GetValue<string>() is { } use
                && map["From"] is JsonArray from
                && definitions.TryGetValue(use, out JsonObject? definition)
                && KindOf(definition) is { } usedKind
                && InferredKinds.Contains(usedKind, StringComparer.Ordinal))
            {
                AddJsonInputs(definition, from);
            }

            foreach ((_, JsonNode? child) in map)
            {
                if (child is not null)
                {
                    Fill(child, definitions);
                }
            }

            return;
        }

        if (node is JsonArray items)
        {
            foreach (JsonNode item in items.OfType<JsonNode>())
            {
                Fill(item, definitions);
            }
        }
    }

    private static string? KindOf(JsonObject map) =>
        map["Kind"]?.GetValue<string>();

    private static void AddJsonInputs(JsonObject node, JsonNode? fromNode)
    {
        if (fromNode is not JsonArray from)
        {
            return;
        }

        if (node["Inputs"] is not JsonArray inputs)
        {
            inputs = [];
            node["Inputs"] = inputs;
        }

        HashSet<string> names = [.. inputs
            .OfType<JsonObject>()
            .Select(input => input["Name"]?.GetValue<string>())
            .OfType<string>()];
        foreach (JsonObject group in from.OfType<JsonObject>())
        {
            foreach ((string name, JsonNode? _) in group)
            {
                if (!names.Add(name))
                {
                    continue;
                }

                inputs.Add(new JsonObject
                {
                    ["Name"] = name,
                    ["Type"] = "Text",
                    ["Optional"] = true,
                });
            }
        }
    }
}