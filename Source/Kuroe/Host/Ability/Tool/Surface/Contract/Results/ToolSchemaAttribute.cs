namespace Kuroe.Host.Ability.Tool.Surface.Contract.Results;

/// <summary>为无法由静态类型完整表达的输入或 data 属性补充 schema 片段。</summary>
/// <param name="json">要合并到属性 schema 的 JSON 对象。</param>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ToolSchemaAttribute(string json) : Attribute
{
    /// <summary>schema 片段。</summary>
    public string Json { get; } = json;
}
