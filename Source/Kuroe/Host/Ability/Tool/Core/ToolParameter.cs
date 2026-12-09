using System.Text.Json;

namespace Kuroe.Host.Ability.Tool;

/// <summary>函数的一个参数。真假参数在交给模型的 schema 里是布尔，列表参数是字符串数组，其余默认是字符串；给出 <paramref name="Schema"/> 时按该 schema 声明，只用于标量参数。路径参数仍是字符串，调用前按路径解析与校验。</summary>
/// <param name="Name">参数名，调用体按它取实参。</param>
/// <param name="Description">给模型的说明。</param>
/// <param name="Flag">该参数是布尔值，缺省为字符串；与 <paramref name="List"/>、<paramref name="Path"/>、<paramref name="Required"/>、<paramref name="AllowLeadingDash"/> 互斥。</param>
/// <param name="Required">模型是否必须给出，缺省为否。</param>
/// <param name="List">该参数是字符串列表，模型以数组或单个字符串给出；与 <paramref name="Flag"/> 互斥，可与 <paramref name="Path"/> 组合。</param>
/// <param name="Path">该参数是路径，调用前按 <paramref name="PathAccess"/> 与工具声明的路径范围校验。</param>
/// <param name="PathAccess">路径的准入规则，null 表示只执行路径范围边界。</param>
/// <param name="AllowLeadingDash">实参允许以 - 开头，缺省拒绝；只对非路径的文本参数有效，布尔与路径参数不能使用。</param>
/// <param name="Schema">参数在模型工具定义里的完整 JSON Schema，自带说明；只用于标量参数，给出时替代按参数形态生成的类型与说明。</param>
/// <param name="DefaultFlag">布尔参数未给出时的值；布尔参数必须给出，非布尔参数不能给出。</param>
public sealed record ToolParameter(
    ToolName Name,
    string Description,
    bool Flag = false,
    bool Required = false,
    bool List = false,
    bool Path = false,
    ToolPathAccess? PathAccess = null,
    bool AllowLeadingDash = false,
    JsonElement? Schema = null,
    bool? DefaultFlag = null)
{
    /// <summary>这次调用是否给出了该参数：布尔参数为真、列表参数非空、其余参数取到 JSON 文本。</summary>
    public bool IsGiven(ToolArguments arguments) => this switch
    {
        { Flag: true } => arguments.Flag(Name) == true,
        { List: true } => (arguments.List(Name) ?? []).Count > 0,
        _ => arguments.Has(Name),
    };

    /// <summary>这次调用是否给出了该参数的值：列表参数非空，其余参数出现在实参里。布尔为假也算给出了值。</summary>
    public bool IsPresent(ToolArguments arguments) => this switch
    {
        { List: true } => (arguments.List(Name) ?? []).Count > 0,
        _ => arguments.Has(Name),
    };

    /// <summary>布尔参数未给出时的值。布尔参数必须给出默认值。</summary>
    public bool FlagDefault =>
        DefaultFlag ?? throw new InvalidOperationException($"布尔参数 {Name.Value} 没有默认值。");
}