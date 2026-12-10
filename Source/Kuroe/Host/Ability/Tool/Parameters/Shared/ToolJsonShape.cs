using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Parameters.Shared;

/// <summary>JSON 类型：schema 由类型元数据生成，实参出现即算有值。</summary>
internal sealed record ToolJsonShape<T>(JsonTypeInfo<T> TypeInfo) : ToolParameterShape
{
    public override void WriteSchema(Utf8JsonWriter writer, string description) =>
        ToolParameterSchema.FromType(TypeInfo, description).WriteTo(writer);

    public override bool HasValue(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);

    public override bool IsPresent(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);
}