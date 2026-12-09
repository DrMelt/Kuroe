using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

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

/// <summary>JSON 类型：schema 由类型元数据生成，实参出现即算有值。</summary>
internal sealed record ToolJsonShape<T>(JsonTypeInfo<T> TypeInfo) : ToolParameterShape
{
    public override void WriteSchema(Utf8JsonWriter writer, string description) =>
        ToolJsonSchema.Of(TypeInfo, description).WriteTo(writer);

    public override bool HasValue(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);

    public override bool IsPresent(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);
}

/// <summary>完整 schema：schema 原样写出，实参出现即算有值。</summary>
internal sealed record ToolSchemaShape(JsonElement JsonSchema) : ToolParameterShape
{
    public override void WriteSchema(Utf8JsonWriter writer, string description) =>
        JsonSchema.WriteTo(writer);

    public override bool HasValue(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);

    public override bool IsPresent(ToolName name, ToolArguments arguments) =>
        arguments.Has(name);
}