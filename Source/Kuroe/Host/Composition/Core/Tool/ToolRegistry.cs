using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;

namespace Kuroe.Host.Composition.Tool;

/// <summary>运行期工具注册表：装配期并入工具源提供全量定义，首次读取后固定，按工具面过滤可用定义。</summary>
internal sealed class ToolRegistry
{
    private readonly List<IToolSource> _sources = [];
    private readonly List<ToolDefinition> _definitions = [];
    private bool _sealed;

    /// <summary>建立空的运行期工具注册表。</summary>
    public ToolRegistry()
    {
    }

    /// <summary>以给定工具源建立注册表。</summary>
    public ToolRegistry(IEnumerable<IToolSource> sources)
    {
        foreach (IToolSource source in sources)
        {
            Add(source);
        }
    }

    /// <summary>全部已注册工具源，按注册序。</summary>
    public IReadOnlyList<IToolSource> Sources
    {
        get
        {
            Seal();
            return _sources;
        }
    }

    /// <summary>全部工具定义，按来源与声明序。</summary>
    public IReadOnlyList<ToolDefinition> Definitions
    {
        get
        {
            Seal();
            return _definitions;
        }
    }

    /// <summary>给定工具面内的可用工具定义，按声明序。</summary>
    public IReadOnlyList<ToolDefinition> Within(IReadOnlyList<ToolPath> paths)
    {
        Seal();
        return [.. _definitions.Where(definition => paths.Any(path => path.Allows(definition.Path.Value)))];
    }

    /// <summary>并入一个工具源，首次读取后不再允许并入。</summary>
    internal void Add(IToolSource source)
    {
        if (_sealed)
        {
            throw new InvalidOperationException("工具注册表已固定，不能继续并入工具源。");
        }

        _sources.Add(source);
        _definitions.AddRange(source.Definitions);
    }

    /// <summary>固定注册表内容。</summary>
    private void Seal() => _sealed = true;
}
