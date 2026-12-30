namespace Kuroe.Host.Ability.Tool.Json;

/// <summary>一份工具配置文档解释出的内容：配置工具与随文档声明的其他配置段。</summary>
/// <param name="Tools">配置工具。</param>
/// <param name="Sections">随文档声明的其他配置段，由格式项目定义类型，装配层按具体类型读取。</param>
public sealed record ToolConfigContent(
    IReadOnlyList<ConfiguredTool> Tools,
    IReadOnlyList<IToolConfigSection> Sections)
{
    /// <summary>只包含配置工具、没有其他配置段的内容。</summary>
    public static ToolConfigContent OfTools(IEnumerable<ConfiguredTool> tools) => new([.. tools], []);
}
