using Kuroe.ConsoleTui.Ports;

namespace Kuroe.ConsoleTui.Presentation;

/// <summary>设置页的文案与行：用户层文件路径、按节列出的设置项与逐项来源标记，
/// 以及改动影响的两句措辞。改动是否生效由库给出的影响决定，这一层只按影响选措辞。</summary>
internal static class SettingLines
{
    /// <summary>用户层文件路径的一行前缀。</summary>
    public const string UserLayer = "用户层文件：";

    /// <summary>用户层已设置该项。</summary>
    public const string Set = "用户层已设置";

    /// <summary>用户层未设置该项。</summary>
    public const string Unset = "用户层未设置";

    /// <summary>改动即时生效。</summary>
    public const string Applied = "已保存并生效。";

    /// <summary>改动需要重启后生效。</summary>
    public const string Restart = "已保存，重启后生效。";

    /// <summary>改动会让下一轮对话清空上下文。</summary>
    public const string HistoryInvalidated = "下一轮对话将清空上下文。";

    /// <summary>改动只影响新建会话的回复语言。</summary>
    public const string NewSessions = "内置助手语言已变更，已有会话保持原语言，新建会话使用新语言。";

    /// <summary>该路径未在用户层设置，无需删除。</summary>
    /// <param name="path">设置项路径。</param>
    public static string NotSet(string path) => $"{path} 未在用户层设置。";

    /// <summary>设置页的正文行：用户层文件路径与按节列出的设置项。</summary>
    /// <param name="userLayerFile">用户层文件路径。</param>
    /// <param name="sections">各配置节。</param>
    public static IReadOnlyList<ContentLine> Of(
        string userLayerFile,
        IReadOnlyList<SettingSectionView> sections)
    {
        List<ContentLine> lines = [new ContentLine($"{UserLayer}{userLayerFile}", Tone.Hint)];

        foreach (SettingSectionView section in sections)
        {
            lines.Add(new ContentLine(section.Name, Tone.Section));
            lines.AddRange(section.Entries.Select(Entry));
        }

        return lines;
    }

    /// <summary>设置项编辑页的正文行：路径、项名、当前值与来源。</summary>
    /// <param name="entry">设置项。</param>
    public static IReadOnlyList<ContentLine> Detail(SettingEntryView entry) =>
    [
        new($"设置项：{entry.Path}", Tone.Normal),
        new($"名称：{entry.Name}", Tone.Normal),
        new($"当前值：{entry.Value}", Tone.Normal),
        new($"来源：{(entry.FromUserLayer ? Set : Unset)}", entry.FromUserLayer ? Tone.Normal : Tone.Hint),
    ];

    /// <summary>选择设置项时的一项。</summary>
    /// <param name="entry">设置项。</param>
    public static string PickItem(SettingEntryView entry) =>
        $"{entry.Path} · {Truncation.Marked(entry.Value, Truncation.ValueLimit)} · "
        + (entry.FromUserLayer ? Set : Unset);

    /// <summary>一个设置项的一行：路径、当前值与来源。</summary>
    private static ContentLine Entry(SettingEntryView entry) =>
        new(
            $"  {entry.Path} · {Truncation.Marked(entry.Value, Truncation.ValueLimit)} · "
            + (entry.FromUserLayer ? Set : Unset),
            entry.FromUserLayer ? Tone.Normal : Tone.Hint);

    /// <summary>按库给出的影响选出一行结果与随后的说明。</summary>
    /// <param name="effect">改动的影响。</param>
    public static (string Result, IReadOnlyList<string> Notes) Effect(ChangeEffectView effect)
    {
        List<string> notes = [];
        if (effect.InvalidatesHistory)
        {
            notes.Add(HistoryInvalidated);
        }

        if (effect.AffectsNewDialogueSessions)
        {
            notes.Add(NewSessions);
        }

        return (effect.RequiresRestart ? Restart : Applied, notes);
    }
}