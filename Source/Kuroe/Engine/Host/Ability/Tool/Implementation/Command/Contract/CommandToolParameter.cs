using System.Text.Json;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

/// <summary>命令模板工具的参数数据：参数名、说明、必填、值形态与命令层规则。参数结构与规则由命令工具自行维护。</summary>
/// <param name="Name">参数名。</param>
/// <param name="Description">给模型的说明。</param>
/// <param name="Required">模型是否必须给出。</param>
/// <param name="IsList">参数是文本列表。</param>
/// <param name="IsFlag">参数是布尔开关。</param>
/// <param name="AllowLeadingDash">实参允许以 - 开头。</param>
/// <param name="IsPath">该参数按路径解析。</param>
/// <param name="PathAccess">路径准入，非路径参数为空。</param>
/// <param name="DefaultFlag">布尔参数的默认值，非布尔参数为空。</param>
public sealed record CommandToolParameter(
    ToolName Name,
    string Description,
    bool Required,
    bool IsList,
    bool IsFlag,
    bool AllowLeadingDash,
    bool IsPath,
    ToolFilePathAccess? PathAccess,
    bool? DefaultFlag)
{
    /// <summary>参数是文本形态。</summary>
    public bool IsText => !IsFlag;

    /// <summary>文本参数。</summary>
    public static CommandToolParameter Text(
        ToolName name,
        string description,
        bool required = false,
        bool allowLeadingDash = false) =>
        new(name, description, required, false, false, allowLeadingDash, false, null, null);

    /// <summary>文本列表参数。</summary>
    public static CommandToolParameter TextList(
        ToolName name,
        string description,
        bool required = false,
        bool allowLeadingDash = false) =>
        new(name, description, required, true, false, allowLeadingDash, false, null, null);

    /// <summary>布尔开关参数。</summary>
    public static CommandToolParameter Flag(
        ToolName name,
        string description,
        bool defaultFlag) =>
        new(name, description, false, false, true, false, false, null, defaultFlag);

    /// <summary>路径标量参数。</summary>
    public static CommandToolParameter Path(
        ToolName name,
        string description,
        bool required = false,
        ToolFilePathAccess? pathAccess = null) =>
        new(name, description, required, false, false, false, true, pathAccess, null);

    /// <summary>路径列表参数。</summary>
    public static CommandToolParameter PathList(
        ToolName name,
        string description,
        bool required = false,
        ToolFilePathAccess? pathAccess = null) =>
        new(name, description, required, true, false, false, true, pathAccess, null);

    /// <summary>这次调用给出的文本值，布尔参数为空。</summary>
    public IReadOnlyList<string> Values(CommandToolInput arguments)
    {
        if (IsFlag)
        {
            return [];
        }

        if (IsList)
        {
            return arguments.List(Name) ?? [];
        }

        return arguments.Text(Name) is { } text ? [text] : [];
    }

    /// <summary>这次调用是否取到可用值。</summary>
    public bool HasValue(CommandToolInput arguments) =>
        IsFlag ? arguments.Flag(Name) == true : Values(arguments).Count > 0;

    /// <summary>这次调用是否出现实参。布尔为假也算出现。</summary>
    public bool IsPresent(CommandToolInput arguments) =>
        IsFlag ? arguments.Has(Name) : Values(arguments).Count > 0;

    /// <summary>把参数 schema 写到输入对象。</summary>
    public void WriteSchema(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        if (IsFlag)
        {
            writer.WriteString("type", "boolean");
            writer.WriteBoolean("default", DefaultFlag ?? false);
        }
        else if (IsList)
        {
            writer.WriteString("type", "array");
            writer.WriteStartObject("items");
            writer.WriteString("type", "string");
            writer.WriteEndObject();
        }
        else
        {
            writer.WriteString("type", "string");
        }

        writer.WriteString("description", Description);
        writer.WriteEndObject();
    }
}
