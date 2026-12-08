namespace Kuroe.Console.Presentation;

/// <summary>页面底部的一条操作提示：按键与说明。键名与说明分别取色调。</summary>
/// <param name="Key">按键名。</param>
/// <param name="Text">操作说明。</param>
internal sealed record PageHint(string Key, string Text);