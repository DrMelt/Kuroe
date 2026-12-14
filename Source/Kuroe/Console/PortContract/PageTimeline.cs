using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>时间线的一项：稳定标识、头部元信息、完整正文与色调。折叠与展开状态由界面保存，
/// 正文保留完整原文，不在这里裁剪。</summary>
/// <param name="Key">稳定标识，刷新后据此恢复展开与选中状态。</param>
/// <param name="Header">折叠时显示的元信息，不承载正文。</param>
/// <param name="Body">展开时显示的完整正文。</param>
/// <param name="HeaderTone">头部的呈现色调。</param>
/// <param name="BodyTone">正文的呈现色调。</param>
/// <param name="Expanded">首次显示时是否展开。</param>
internal sealed record PageTimelineItem(
    string Key,
    string Header,
    string Body,
    Tone HeaderTone,
    Tone BodyTone,
    bool Expanded);
