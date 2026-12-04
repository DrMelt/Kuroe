using Kuroe.Console.Presentation;

namespace Kuroe.Console.Ports;

/// <summary>对话工作区：会话信息、左侧会话项、消息流与底部输入栏。页面容器只按这些通用形状渲染，不解释助手业务。</summary>
/// <param name="Key">当前会话标识，切换会话时用于清空输入栏。</param>
/// <param name="Title">主区标题，取当前会话标题。</param>
/// <param name="Header">主区顶部的固定信息行。</param>
/// <param name="Sessions">左侧会话项，首项为新建会话。</param>
/// <param name="Messages">消息流。</param>
/// <param name="Composer">底部输入栏。</param>
internal sealed record PageChat(
    string Key,
    string Title,
    IReadOnlyList<ContentLine> Header,
    IReadOnlyList<ChatEntry> Sessions,
    IReadOnlyList<ChatMessage> Messages,
    ChatComposer Composer);

/// <summary>左侧会话栏的一项：文案、色调、是否为当前会话与选择动作。</summary>
/// <param name="Text">显示文案。</param>
/// <param name="Tone">呈现色调。</param>
/// <param name="Current">是否为当前会话。</param>
/// <param name="Action">选择该项时执行的动作。</param>
internal sealed record ChatEntry(string Text, Tone Tone, bool Current, PageRowAction Action);

/// <summary>消息流的一条：角色标题、角色色调、正文、正文色调与是否用户消息。</summary>
/// <param name="Speaker">角色标题，系统提示时为空。</param>
/// <param name="SpeakerTone">角色标题的色调。</param>
/// <param name="Text">正文。</param>
/// <param name="TextTone">正文色调。</param>
/// <param name="FromUser">是否用户消息，决定左右对齐。</param>
internal sealed record ChatMessage(
    string Speaker,
    Tone SpeakerTone,
    string Text,
    Tone TextTone,
    bool FromUser);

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