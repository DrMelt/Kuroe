using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Parameters.Shared;

/// <summary>完整 schema：schema 原样写出，实参出现即算有值。</summary>
internal sealed record ToolSchemaShape(ToolParameterSchema JsonSchema) : ToolParameterShape
{
    public override void WriteSchema(Utf8JsonWriter writer, string description) =>
        JsonSchema.WriteTo(writer);

    public override bool HasValue(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);

    public override bool IsPresent(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);
}