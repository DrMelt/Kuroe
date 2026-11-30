using System.Text.Json;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Json;

/// <summary>命令工具文件的形状：文件里的字段名与类型在此固定，读入后装配成定义。属性必须可写。</summary>
internal sealed class CommandToolFileDto
{
    /// <summary>顶层命令工具定义列表。</summary>
    public List<CommandToolDto> Tools { get; set; } = [];
}

/// <summary>文件里的一个命令工具。</summary>
internal sealed class CommandToolDto
{
    /// <summary>函数名，构成完整路径的末段。</summary>
    public string? Name { get; set; }

    /// <summary>工具路径的分组部分，完整路径由分组加函数名构成；省略时完整路径即函数名。</summary>
    public string? Group { get; set; }

    /// <summary>给模型的说明。</summary>
    public string? Description { get; set; }

    /// <summary>命令行模板。数组的每一项是一个参数项，字符串或带省略声明的对象。</summary>
    public List<JsonElement>? Template { get; set; }

    /// <summary>参数声明。</summary>
    public List<CommandParameterDto>? Parameters { get; set; }

    /// <summary>路径变量名，值由使用处的端口映射提供。变量名在模板与 Directory 中以 {名字} 引用。</summary>
    public List<string>? Variables { get; set; }

    /// <summary>程序工作目录的模板，可含路径变量；省略时取路径变量 root 的值，没有时取工作区根。</summary>
    public string? WorkingPath { get; set; }

    /// <summary>命令超时秒数。</summary>
    public int? TimeoutSeconds { get; set; }

    /// <summary>命令输出上限。</summary>
    public int? OutputLimit { get; set; }
}

/// <summary>文件里的一个参数声明。</summary>
internal sealed class CommandParameterDto
{
    /// <summary>参数名，模板占位符按它匹配。</summary>
    public string? Name { get; set; }

    /// <summary>给模型的说明。</summary>
    public string? Description { get; set; }

    /// <summary>该参数是布尔值，模型以真假给出。</summary>
    public bool Flag { get; set; }

    /// <summary>模型是否必须给出该参数。</summary>
    public bool Required { get; set; }

    /// <summary>该参数是字符串列表，模型以数组给出。</summary>
    public bool List { get; set; }

    /// <summary>该参数是路径，实参按工作路径解析并限制在工作路径内。</summary>
    public bool Path { get; set; }

    /// <summary>实参允许以 - 开头；只对非路径参数有效，路径参数进入命令行时解析为绝对路径。</summary>
    public bool AllowLeadingDash { get; set; }

    /// <summary>路径的白名单条目，为空时不限制。</summary>
    public List<string>? Allow { get; set; }

    /// <summary>路径的黑名单条目，命中即拒绝。</summary>
    public List<string>? Deny { get; set; }
}

/// <summary>模板里的参数项。<see cref="Text"/> 是命令行文字，<see cref="OmitWhenMissing"/> 是关联参数名。</summary>
internal sealed class CommandToolTemplateItemDto
{
    /// <summary>命令行文字，可含 {参数名} 占位符。</summary>
    public string? Text { get; set; }

    /// <summary>关联参数名，该参数缺省时整个参数项消失。</summary>
    public string? OmitWhenMissing { get; set; }
}
