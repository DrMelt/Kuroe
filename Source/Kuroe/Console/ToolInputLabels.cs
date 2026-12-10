using System.Text.Json;

namespace Kuroe.Console;

/// <summary>工具输入 schema 的展示名。</summary>
internal static class ToolInputLabels
{
    /// <summary>参数表的展示：列表参数加 []，必填参数加 *，参数之间用、分隔。</summary>
    public static string Labels(JsonElement schema)
    {
        if (!schema.TryGetProperty("properties", out JsonElement properties))
        {
            return string.Empty;
        }

        HashSet<string> required = Required(schema);

        return string.Join(
            "、",
            properties.EnumerateObject().Select(property =>
                property.Name
                + (IsList(property.Value) ? "[]" : string.Empty)
                + (required.Contains(property.Name) ? "*" : string.Empty)));
    }

    /// <summary>schema 的必填参数名。</summary>
    private static HashSet<string> Required(JsonElement schema) =>
        schema.TryGetProperty("required", out JsonElement required)
            ? [.. required.EnumerateArray().Select(name => name.GetString() ?? string.Empty)]
            : [];

    /// <summary>参数 schema 是否为数组。</summary>
    private static bool IsList(JsonElement schema) =>
        schema.TryGetProperty("type", out JsonElement type) && type.ValueKind == JsonValueKind.String
            && type.GetString() == "array";
}
