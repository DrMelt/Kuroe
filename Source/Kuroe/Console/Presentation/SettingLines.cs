using Kuroe.Console.Input;
using Kuroe.Console.Ports;

namespace Kuroe.Console.Presentation;

/// <summary>设置页的文案、表格列与编辑表单项：用户层文件路径、只列出可编辑项并逐项标注来源，
/// 编辑页把当前值作为输入初值。改动是否生效由库给出的影响决定，这一层只按影响选措辞。</summary>
internal static class SettingLines
{
    /// <summary>用户层文件路径的字段标签。</summary>
    public const string UserLayer = "用户层文件";

    /// <summary>该项已在用户层设置。</summary>
    public const string Set = "用户层";

    /// <summary>该项取默认值。</summary>
    public const string Unset = "默认";

    /// <summary>可编辑设置表的区块标题。</summary>
    public const string TableTitle = "可编辑设置";

    /// <summary>设置项编辑表单的标题。</summary>
    public const string FormTitle = "设置项";

    /// <summary>没有可编辑设置项时的一行提示。</summary>
    public const string NoEntries = "没有可编辑的设置项。";

    /// <summary>表单提交空值时的一行警告。</summary>
    public const string EmptyValue = "值不能为空。";

    /// <summary>设置项编辑表单的提交提示。</summary>
    public const string EditHint = "F2 或 Ctrl+Enter 提交；文本按字符串保存。";

    /// <summary>改动即时生效。</summary>
    public const string Applied = "已保存并生效。";

    /// <summary>改动需要重启后生效。</summary>
    public const string Restart = "已保存，重启后生效。";

    /// <summary>改动会让下一轮对话清空上下文。</summary>
    public const string HistoryInvalidated = "下一轮对话将清空上下文。";

    /// <summary>改动只影响新建会话的回复语言。</summary>
    public const string NewSessions = "内置助手语言已变更，已有会话保持原语言，新建会话使用新语言。";

    /// <summary>可编辑设置表的列名。</summary>
    public static readonly IReadOnlyList<string> Columns = ["节", "项", "当前值", "来源"];

    private const int SectionLimit = 8;

    private const int NameLimit = 20;

    private const int ValueLimit = 30;

    /// <summary>该路径未在用户层设置，无需删除。</summary>
    /// <param name="path">设置项路径。</param>
    public static string NotSet(string path) => $"{path} 未在用户层设置。";

    /// <summary>设置页的字段：用户层文件路径。</summary>
    /// <param name="userLayerFile">用户层文件路径。</param>
    public static PageField FileField(string userLayerFile) => new(UserLayer, userLayerFile, Tone.Hint);

    /// <summary>可编辑设置表的一行：节、项、当前值与来源，取值过长时截断并标注。</summary>
    /// <param name="section">所属节。</param>
    /// <param name="entry">设置项。</param>
    public static PageTableRow Row(string section, SettingEntryView entry) =>
        new(
            [
                Truncation.Marked(section, SectionLimit),
                Truncation.Marked(entry.Name, NameLimit),
                Truncation.Marked(entry.Value, ValueLimit),
                Source(entry),
            ],
            Tone: entry.FromUserLayer ? Tone.Normal : Tone.Hint);

    /// <summary>设置项编辑表单的项：路径、项名、当前值与可编辑的新值，未在用户层设置时新值为空。</summary>
    /// <param name="entry">设置项。</param>
    public static IReadOnlyList<FormItem> DetailItems(SettingEntryView entry) =>
    [
        new FormValue("路径", entry.Path),
        new FormValue("名称", entry.Name),
        new FormValue("当前值", entry.Value, Source(entry)),
        new FormField("值", entry.FromUserLayer ? entry.Value : string.Empty),
    ];

    /// <summary>设置项编辑页的说明行：取值的书写提示。</summary>
    /// <param name="entry">设置项。</param>
    public static IReadOnlyList<ContentLine> DetailNotes(SettingEntryView entry) =>
        string.IsNullOrEmpty(entry.ValueHint)
            ? []
            : [new ContentLine($"取值：{entry.ValueHint}", Tone.Hint)];

    /// <summary>来源的展示名。</summary>
    /// <param name="entry">设置项。</param>
    public static string Source(SettingEntryView entry) => entry.FromUserLayer ? Set : Unset;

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