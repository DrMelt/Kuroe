using System.Text.Json;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

/// <summary>函数的一个参数：参数名、说明、值形态与是否必填。值形态负责 schema、取值与出现判断，构造时校验形态与必填规则；命令规则与路径规则不进入参数声明。</summary>
public sealed record ToolParameter
{
    /// <summary>创建参数声明。值形态不能为空，布尔开关不能必填。</summary>
    public ToolParameter(
        ToolName name,
        string description,
        ToolParameterShape shape,
        bool required)
    {
        ArgumentNullException.ThrowIfNull(shape);

        if (shape is IToolFlagParameter && required)
        {
            throw new ArgumentException("布尔参数不能必填。", nameof(required));
        }

        Name = name;
        Description = description;
        Shape = shape;
        Required = required;
    }

    /// <summary>参数名，调用体按它取实参。</summary>
    public ToolName Name { get; }

    /// <summary>给模型的说明。</summary>
    public string Description { get; }

    /// <summary>模型是否必须给出。</summary>
    public bool Required { get; }

    /// <summary>值形态。</summary>
    public ToolParameterShape Shape { get; }

    /// <summary>把参数写成模型工具定义里的属性 schema。</summary>
    public void WriteSchema(Utf8JsonWriter writer) => Shape.WriteSchema(writer, Description);

    /// <summary>这次调用是否取到可用值。</summary>
    public bool HasValue(ToolArguments arguments) => Shape.HasValue(Name, arguments);

    /// <summary>这次调用是否出现实参。</summary>
    public bool IsPresent(ToolArguments arguments) => Shape.IsPresent(Name, arguments);

    /// <summary>参数未给出时的值，没有默认值时为空。</summary>
    public bool TryGetDefault(out object? value) => Shape.TryGetDefault(out value);
}