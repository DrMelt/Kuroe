using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;

namespace Kuroe.Host.Composition.Tool;

/// <summary>工具面附加策略：装配期登记每次执行附加的工具路径，首次读取后固定。</summary>
internal sealed class ToolFacePolicy
{
    private readonly List<ToolPath> _paths = [];
    private bool _sealed;

    /// <summary>建立空的工具面附加策略。</summary>
    public ToolFacePolicy()
    {
    }

    /// <summary>以给定附加路径建立策略。</summary>
    public ToolFacePolicy(IEnumerable<ToolPath> paths)
    {
        foreach (ToolPath path in paths)
        {
            Add(path);
        }
    }

    /// <summary>每次执行附加到工具面的工具路径，按登记顺序去重。</summary>
    public IReadOnlyList<ToolPath> Paths
    {
        get
        {
            _sealed = true;
            return [.. _paths.Distinct()];
        }
    }

    /// <summary>登记一条附加路径，首次读取后不再允许登记。</summary>
    internal void Add(ToolPath path)
    {
        if (_sealed)
        {
            throw new InvalidOperationException("工具面附加策略已固定，不能继续登记附加路径。");
        }

        _paths.Add(path);
    }
}
