using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

namespace Kuroe.Host.Ability.Tool.Parameters.Shared;

/// <summary>布尔开关：schema 为布尔并带默认值，为真才算有值，为假也算出现。</summary>
internal sealed record ToolFlagShape(bool DefaultFlag) : ToolParameterShape, IToolFlagParameter
{
    public override void WriteSchema(Utf8JsonWriter writer, string description)
    {
        writer.WriteStartObject();
        writer.WriteString("type", "boolean");
        writer.WriteBoolean("default", DefaultFlag);
        writer.WriteString("description", description);
        writer.WriteEndObject();
    }

    public override bool HasValue(ToolName name, ToolArguments arguments) =>
        arguments.Flag(name) == true;

    public override bool IsPresent(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);

    public override bool TryGetDefault(out object? value)
    {
        value = DefaultFlag;

        return true;
    }
}