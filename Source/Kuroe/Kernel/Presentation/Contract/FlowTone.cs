namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>表现元素的语义色调。色调只表达语义，不表达终端颜色、焦点、布局与命令。</summary>
public enum FlowTone
{
    /// <summary>普通内容。</summary>
    Normal,

    /// <summary>提示，补充说明而不影响判定。</summary>
    Hint,

    /// <summary>警告，存在需要注意的情况。</summary>
    Warning,

    /// <summary>错误，内容表明失败或不合法。</summary>
    Error,

    /// <summary>成功，内容表明达成。</summary>
    Success,
}