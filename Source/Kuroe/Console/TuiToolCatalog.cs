using Kuroe.Console.Ports;
using Kuroe.Host.Ability.Runner.Llm.Tools;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Json;

namespace Kuroe.Console;

/// <summary>工具目录端口的实现：把宿主工具集合的定义与配置文件声明的配置形态原样交成只读条目，
/// 不建立任何调用体，也不触发调用。</summary>
/// <param name="tools">宿主工具集合。</param>
/// <param name="configured">配置文件里声明的工具，用于取配置形态。</param>
internal sealed class TuiToolCatalog(
    ToolCollection tools,
    IReadOnlyList<ConfiguredTool> configured) : IToolCatalog
{
    /// <inheritdoc/>
    public IReadOnlyList<ToolCatalogEntry> All() =>
    [
        .. tools.Definitions.Select(definition => new ToolCatalogEntry(
            definition.Path.Value,
            definition.Path.Name.Value,
            definition.Description,
            definition.Parameters.Labels(),
            Configuration(definition.Path))),
    ];

    /// <summary>配置文件里声明的配置形态，不是配置文件声明的工具时为空。</summary>
    private string? Configuration(ToolPath path) =>
        configured.FirstOrDefault(tool => tool.Definition.Path == path)?.Configuration;
}