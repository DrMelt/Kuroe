using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

namespace Kuroe.Host.Ability.Tool.Parameters.Shared;

/// <summary>文本列表：schema 为字符串数组，列表非空才算有值。</summary>
internal sealed record ToolTextListShape : ToolParameterShape, IToolTextParameter
{
    public bool IsList => true;

    public IReadOnlyList<string> Values(ToolName name, ToolArguments arguments) =>
        arguments.List(name) ?? [];

    public override void WriteSchema(Utf8JsonWriter writer, string description)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "array");
        writer.WriteStartObject("items");
        writer.WriteString("type", "string");
        writer.WriteEndObject();
        writer.WriteString("description", description);
        writer.WriteEndObject();
    }

    public override bool HasValue(ToolName name, ToolArguments arguments) =>
        Values(name, arguments).Count > 0;

    public override bool IsPresent(ToolName name, ToolArguments arguments) =>
        HasValue(name, arguments);
}