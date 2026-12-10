using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

namespace Kuroe.Host.Ability.Tool.Parameters.Shared;

/// <summary>文本标量：schema 为字符串，取到文本才算有值。</summary>
internal sealed record ToolTextShape : ToolParameterShape, IToolTextParameter
{
    public bool IsList => false;

    public IReadOnlyList<string> Values(ToolName name, ToolArguments arguments) =>
        arguments.Text(name) is { } text ? [text] : [];

    public override void WriteSchema(Utf8JsonWriter writer, string description)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "string");
        writer.WriteString("description", description);
        writer.WriteEndObject();
    }

    public override bool HasValue(ToolName name, ToolArguments arguments) =>
        Values(name, arguments).Count > 0;

    public override bool IsPresent(ToolName name, ToolArguments arguments) =>
        HasValue(name, arguments);
}