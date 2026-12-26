namespace Kuroe.Presentation.Contract;

/// <summary>交互端口：单行、可留空单行、凭据、多行、多字段表单、打开文件、保存文件、选择目录、带框选择与确认十种读入，
/// 全部阻塞返回。逻辑层只经此取输入，按键级行为由实现承担。</summary>
public interface IInteractionPort
{
    /// <summary>读一行文本，Esc 或空输入返回 null。</summary>
    string? Ask(string label);

    /// <summary>读一行可留空的文本，Esc 返回 null，空输入返回空串。</summary>
    string? AskOptional(string label);

    /// <summary>读一行凭据，输入按掩码回显，Esc 或空输入返回 null。</summary>
    string? AskSecret(string label);

    /// <summary>读多行文本，回车换行，F2 或 Ctrl+Enter 提交，Esc 或空内容返回 null。
    /// 给出初值时编辑器以该值初始化，提交即带上该值，用户仍可修改。</summary>
    string? AskMultiline(string label, string? initial = null);

    /// <summary>读一张多字段表单，字段按给出顺序同时呈现，整张表一次提交；多行字段回车换行，Tab 切换字段，
    /// F2 或 Ctrl+Enter 提交整张表；Esc 或取消返回 null。</summary>
    IReadOnlyList<string>? AskFields(string title, IReadOnlyList<FormField> fields);

    /// <summary>用文件选择对话框选择一个已有文件，取消返回 null。</summary>
    string? AskOpenFile(string title);

    /// <summary>用文件选择对话框选择保存目标，取消返回 null。</summary>
    string? AskSaveFile(string title);

    /// <summary>用目录选择对话框选择一个已有目录，取消返回 null。</summary>
    string? AskOpenDirectory(string title);

    /// <summary>带框选择一项，Esc 返回取消结果。</summary>
    MenuChoice<T> Choose<T>(string title, IReadOnlyList<T> choices, Func<T, string> label, T cancel)
        where T : notnull;

    /// <summary>再确认一次，默认停在保留现状的选项，只有选中确认项才为真。</summary>
    bool Confirm(string title, string confirmLabel, string keepLabel);
}
