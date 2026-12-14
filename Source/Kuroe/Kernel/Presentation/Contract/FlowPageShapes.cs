namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>页面形态的常量表，流程实现与宿主共用同一批取值。</summary>
public static class FlowPageShapes
{
    /// <summary>块页面：流程视图按表现段逐块组织。</summary>
    public static FlowPageShape Block { get; } = new("block");

    /// <summary>对话页面：流程视图按对话轮次组织。</summary>
    public static FlowPageShape Chat { get; } = new("chat");
}