namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>在公有输入分组之外追加的输入呈现方式。</summary>
[Flags]
public enum FlowInputPresentation
{
    /// <summary>不追加输入视图。</summary>
    None = 0,

    /// <summary>追加按实际消息逐条呈现的输入视图。</summary>
    Messages = 1,
}
