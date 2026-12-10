using System.Text.Json.Serialization.Metadata;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Parameters.Shared;

/// <summary>参数工厂：集中创建具体值形态，ToolParameter 只依赖抽象形态。</summary>
public static class ToolParameterFactory
{
    /// <summary>文本标量参数。</summary>
    public static ToolParameter Text(
        ToolName name,
        string description,
        bool required = false) =>
        new(name, description, new ToolTextShape(), required);

    /// <summary>文本列表参数。</summary>
    public static ToolParameter TextList(
        ToolName name,
        string description,
        bool required = false) =>
        new(name, description, new ToolTextListShape(), required);

    /// <summary>布尔开关参数，未给出时取默认值。</summary>
    public static ToolParameter Flag(
        ToolName name,
        string description,
        bool defaultFlag) =>
        new(name, description, new ToolFlagShape(defaultFlag), required: false);

    /// <summary>按 JSON 类型声明的参数，schema 由类型元数据生成。</summary>
    public static ToolParameter Json<T>(
        ToolName name,
        string description,
        JsonTypeInfo<T> typeInfo,
        bool required = false) =>
        new(name, description, new ToolJsonShape<T>(typeInfo), required);

    /// <summary>按完整 JSON schema 声明的参数，schema 原样写出。</summary>
    public static ToolParameter Schema(
        ToolName name,
        string description,
        ToolParameterSchema jsonSchema,
        bool required = false) =>
        new(name, description, new ToolSchemaShape(jsonSchema), required);
}