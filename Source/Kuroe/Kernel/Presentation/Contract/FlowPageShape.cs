namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>页面形态：流程视图在界面里以块组织还是按对话轮次组织。形态只表达组织方式，不表达布局与命令。</summary>
/// <param name="Value">形态名。</param>
public readonly record struct FlowPageShape(string Value)
{
    /// <summary>形态名的文本形式。</summary>
    public override string ToString() => Value;
}