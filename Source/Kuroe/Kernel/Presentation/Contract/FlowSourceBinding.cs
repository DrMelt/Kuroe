namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>绑定组内的一条来源绑定：目标输入端口与来源引用。</summary>
/// <param name="Input">目标输入端口名。</param>
/// <param name="Source">来源引用文本，引用解析与显示规则由给出视图的流程实现负责。</param>
public sealed record FlowSourceLink(string Input, string Source);

/// <summary>步骤的一条来源绑定：一组目标输入与来源引用。组内全部输入齐备该组才成立，组间任一组成即可启动。</summary>
public sealed record FlowSourceBinding
{
    /// <summary>按绑定组建立来源绑定，组内至少一条绑定。</summary>
    /// <param name="links">组内的来源绑定。</param>
    public FlowSourceBinding(IReadOnlyList<FlowSourceLink> links)
    {
        if (links.Count == 0)
        {
            throw new ArgumentException("来源绑定组至少包含一条绑定。", nameof(links));
        }

        Links = [.. links];
    }

    /// <summary>组内的来源绑定。</summary>
    public IReadOnlyList<FlowSourceLink> Links { get; }

    /// <summary>一条绑定的展示文本：组内逐项写成 输入←来源，以顿号连接。</summary>
    public string Text => string.Join('、', Links.Select(link => $"{link.Input}←{link.Source}"));

    /// <summary>由单条输入与来源引用建立绑定组。</summary>
    public static FlowSourceBinding From(string input, string source) =>
        new([new FlowSourceLink(input, source)]);

    /// <inheritdoc/>
    public override string ToString() => Text;
}
