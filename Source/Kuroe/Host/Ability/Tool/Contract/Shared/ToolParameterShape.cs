using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Kuroe.Host.Ability.Tool.Contract.Shared;

/// <summary>参数的值形态：写出 schema、读取实参、判断出现与提供默认值。</summary>
public abstract record ToolParameterShape
{
    /// <summary>写出参数的属性 schema。</summary>
    public abstract void WriteSchema(Utf8JsonWriter writer, string description);

    /// <summary>这次调用是否取到可用值。</summary>
    public abstract bool HasValue(ToolName name, ToolArguments arguments);

    /// <summary>这次调用是否出现实参。</summary>
    public abstract bool IsPresent(ToolName name, ToolArguments arguments);

    /// <summary>参数未给出时的值，没有默认值时为空。</summary>
    public virtual bool TryGetDefault(out object? value)
    {
        value = null;

        return false;
    }
}

/// <summary>文本形态的参数，提供文本读取与列表标记。</summary>
public interface IToolTextParameter
{
    /// <summary>参数是文本列表。</summary>
    bool IsList { get; }

    /// <summary>这次调用给出的文本值，未给出时为空。</summary>
    IReadOnlyList<string> Values(ToolName name, ToolArguments arguments);
}

/// <summary>布尔开关形态的参数。</summary>
public interface IToolFlagParameter
{
    /// <summary>未给出时的值。</summary>
    bool DefaultFlag { get; }
}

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