namespace Kuroe.Host.Composition.Configuration.Model;

/// <summary>一个设置项的声明：所属节、项名、生效值的取值方式与取值的书写提示。</summary>
/// <param name="Section">所属节。</param>
/// <param name="Name">项名。</param>
/// <param name="Value">生效值的取值方式。</param>
/// <param name="ValueHint">取值的书写提示，没有时为空串。</param>
internal sealed record SettingDefinition(
    string Section,
    string Name,
    Func<KuroeSettings, object?> Value,
    string ValueHint = "")
{
    /// <summary>规范路径，用户层键、命令参数与呈现共用同一份。</summary>
    public string Path => $"{Section}:{Name}";
}
