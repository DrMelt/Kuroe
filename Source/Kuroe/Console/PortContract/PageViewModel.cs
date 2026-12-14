namespace Kuroe.Console.PortContract;

/// <summary>页面的形态与已备好的内容段：块页面按段序组织正文，对话页面按对话轮次组织，
/// 表单页面在段之后给出可编辑表单。形态只表达组织方式，不含布局、焦点与命令。</summary>
internal abstract record PageViewModel
{
    /// <summary>块页面：正文由一条按阅读顺序排列的段序列组成。</summary>
    /// <param name="Segments">段序列，按阅读顺序。</param>
    public sealed record BlockPage(IReadOnlyList<PageSegment> Segments) : PageViewModel;

    /// <summary>对话页面：正文是对话工作区，左栏会话项与消息流由工作区给出。</summary>
    /// <param name="Chat">对话工作区。</param>
    public sealed record ChatPage(PageChat Chat) : PageViewModel;

    /// <summary>表单页面：段按段序排在正文前部，表单在其后并取满剩余高度。</summary>
    /// <param name="Segments">表单之前的段序列。</param>
    /// <param name="Value">可编辑表单。</param>
    public sealed record FormPage(IReadOnlyList<PageSegment> Segments, PageForm Value) : PageViewModel;
}