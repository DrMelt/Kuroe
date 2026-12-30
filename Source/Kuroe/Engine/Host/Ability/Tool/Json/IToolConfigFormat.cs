using ErrorOr;

namespace Kuroe.Host.Ability.Tool.Json;

/// <summary>工具配置格式：把一份配置文档解释成配置内容，不接触配置的存放方式。承载配置的各类工具各由一个项目实现本接口，
/// 文档的取得由装配层完成，格式标识到实现的对应只在这里。</summary>
public interface IToolConfigFormat
{
    /// <summary>本格式的标识，一份配置文档按它找到格式。</summary>
    string Id { get; }

    /// <summary>解释一份配置文档，给出配置工具与随文档声明的其他配置段，内容不合法时一次给出全部错误。</summary>
    /// <param name="document">配置文档。</param>
    /// <param name="context">解释配置时的上下文。</param>
    ErrorOr<ToolConfigContent> Read(ToolConfigDocument document, ToolConfigContext context);
}