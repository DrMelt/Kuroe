using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>对话工作区：会话信息、左侧会话项、消息流与底部输入栏。页面容器只按这些通用形状渲染，不解释助手业务。
/// 会话项与其它页面的条目同形，消息以有序内容段给出。运行态不在这里，由界面长期持有的会话 ViewModel 保存。</summary>
/// <param name="Key">当前会话标识，切换会话时用于清空输入栏，也是左栏选中项的稳定标识。</param>
/// <param name="Title">主区标题，取当前会话标题。</param>
/// <param name="Header">主区顶部的固定信息行。</param>
/// <param name="Sessions">左侧会话项，与独立会话列表页同出一处，首项为新建会话。</param>
/// <param name="Messages">消息流。</param>
/// <param name="Composer">底部输入栏。</param>
internal sealed record PageChat(
    string Key,
    string Title,
    IReadOnlyList<PageLine> Header,
    IReadOnlyList<PageEntry> Sessions,
    IReadOnlyList<ChatMessage> Messages,
    ChatComposer Composer);

/// <summary>消息流的一条：角色归属与按原始顺序排列的内容段。标题段承载角色标题，
/// 界面按内容段顺序排版并保存可折叠段的展开与选中状态。</summary>
/// <param name="FromUser">是否用户消息，决定左右对齐。</param>
/// <param name="Parts">内容段，按消息的原始顺序。</param>
internal sealed record ChatMessage(
    bool FromUser,
    IReadOnlyList<ChatPart> Parts)
{
    /// <summary>是否由仍在运行的执行给出的临时消息，流式展示沿用同一轮时由会话运行态过滤。</summary>
    public bool Live { get; init; }
}

/// <summary>消息中的一段内容。文本段直接显示若干行；可折叠段折叠时只显示头部，展开时显示完整正文。
/// 折叠与展开状态由界面保存，正文保留完整原文，不在这里裁剪。</summary>
internal abstract record ChatPart
{
    /// <summary>文本段：角色标题、正文或省略提示，行与色调随段给出。</summary>
    /// <param name="Key">稳定标识，没有时为空。</param>
    /// <param name="Lines">内容行。</param>
    public sealed record Text(string? Key, IReadOnlyList<PageLine> Lines) : ChatPart
    {
        /// <summary>一条没有稳定标识的文本段。</summary>
        /// <param name="lines">内容行。</param>
        public static Text Of(IReadOnlyList<PageLine> lines) => new(null, lines);
    }

    /// <summary>可折叠段：稳定标识、头行文本、完整正文与色调。头行文本与正文都可以包含多行，
    /// 头部画成一段文本行，正文仅在展开时显示。</summary>
    /// <param name="Key">稳定标识，刷新后据此恢复展开与选中状态。</param>
    /// <param name="Header">折叠时显示的元信息文本。</param>
    /// <param name="HeaderTone">头部的呈现色调。</param>
    /// <param name="Body">展开时显示的完整正文。</param>
    /// <param name="BodyTone">正文的呈现色调。</param>
    /// <param name="Expanded">首次显示时是否展开。</param>
    public sealed record Block(
        string Key,
        string Header,
        Tone HeaderTone,
        string Body,
        Tone BodyTone,
        bool Expanded) : ChatPart;
}

/// <summary>底部输入栏：标题、可用提示、是否可发送、禁用原因与提交命令。</summary>
/// <param name="Title">输入栏标题。</param>
/// <param name="Hint">可用时的按键提示。</param>
/// <param name="Enabled">当前是否可以发送。</param>
/// <param name="DisabledHint">不可用时的原因提示。</param>
/// <param name="Submit">提交输入时交给页面命令端口的命令。</param>
internal sealed record ChatComposer(
    string Title,
    string Hint,
    bool Enabled,
    string DisabledHint,
    PageCommand Submit);
