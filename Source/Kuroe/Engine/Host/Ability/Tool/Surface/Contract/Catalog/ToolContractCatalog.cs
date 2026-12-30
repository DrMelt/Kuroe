using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Ability.Tool.Surface.Contract.Catalog;

/// <summary>从工具定义与附加契约建立的契约目录。</summary>
/// <remarks>按定义声明序建立契约，附加契约按给出顺序排在后面。</remarks>
/// <param name="definitions">工具定义。</param>
/// <param name="additional">附加契约，例如动态工具服务的装载期契约。</param>
public sealed class ToolContractCatalog(
    IEnumerable<ToolDefinition> definitions,
    IEnumerable<ToolContract>? additional = null) : IToolContractCatalog
{
    /// <inheritdoc/>
    public IReadOnlyList<ToolContract> Contracts { get; } =
        [
            .. definitions.Select(definition => new ToolContract(
                definition.Path.Value,
                definition.PathVariables)),
            .. additional ?? [],
        ];
}