using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Parameters.Shared;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Shared;

/// <summary>命令模板工具的参数：核心参数声明与命令层规则。命令规则不进入核心参数。</summary>
/// <param name="Parameter">核心参数声明。</param>
/// <param name="AllowLeadingDash">实参允许以 - 开头。</param>
/// <param name="IsPath">该参数按路径解析。</param>
/// <param name="PathAccess">路径准入，非路径参数为空。</param>
public sealed record CommandToolParameter(
    ToolParameter Parameter,
    bool AllowLeadingDash,
    bool IsPath,
    ToolPathAccess? PathAccess)
{
    /// <summary>参数名。</summary>
    public ToolName Name => Parameter.Name;

    /// <summary>模型是否必须给出。</summary>
    public bool Required => Parameter.Required;

    /// <summary>参数是文本列表。</summary>
    public bool IsList => Parameter.Shape is IToolTextParameter { IsList: true };

    /// <summary>参数是文本形态。</summary>
    public bool IsText => Parameter.Shape is IToolTextParameter;

    /// <summary>参数是布尔开关。</summary>
    public bool IsFlag => Parameter.Shape is IToolFlagParameter;

    /// <summary>文本参数。</summary>
    public static CommandToolParameter Text(
        ToolName name,
        string description,
        bool required = false,
        bool allowLeadingDash = false) =>
        new(ToolParameterFactory.Text(name, description, required), allowLeadingDash, false, null);

    /// <summary>文本列表参数。</summary>
    public static CommandToolParameter TextList(
        ToolName name,
        string description,
        bool required = false,
        bool allowLeadingDash = false) =>
        new(ToolParameterFactory.TextList(name, description, required), allowLeadingDash, false, null);

    /// <summary>布尔开关参数。</summary>
    public static CommandToolParameter Flag(
        ToolName name,
        string description,
        bool defaultFlag) =>
        new(ToolParameterFactory.Flag(name, description, defaultFlag), false, false, null);

    /// <summary>路径标量参数。</summary>
    public static CommandToolParameter Path(
        ToolName name,
        string description,
        bool required = false,
        ToolPathAccess? pathAccess = null) =>
        new(ToolParameterFactory.Text(name, description, required), false, true, pathAccess);

    /// <summary>路径列表参数。</summary>
    public static CommandToolParameter PathList(
        ToolName name,
        string description,
        bool required = false,
        ToolPathAccess? pathAccess = null) =>
        new(ToolParameterFactory.TextList(name, description, required), false, true, pathAccess);
}
