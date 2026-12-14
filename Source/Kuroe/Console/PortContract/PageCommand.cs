using Kuroe.Console.Presentation;

namespace Kuroe.Console.PortContract;

/// <summary>页面此刻可用的一条命令：标识、可选对象主体与菜单文案。容器只按标识分派，不解释含义，文案取自同一文案表。</summary>
/// <param name="Kind">命令标识。</param>
/// <param name="Subject">命令作用的规范对象标识，没有对象主体的命令为空。</param>
internal sealed record PageCommand(PageCommandKind Kind, string? Subject = null)
{
    /// <summary>菜单文案，取自命令文案表。</summary>
    public string Label => CommandLabels.Of(Kind);

    /// <summary>回答待输入节点的命令。</summary>
    public static PageCommand AnswerPending { get; } = new(PageCommandKind.AnswerPending);

    /// <summary>一次批准全部待批准节点的命令。</summary>
    public static PageCommand ApprovePending { get; } = new(PageCommandKind.ApprovePending);

    /// <summary>提交任务的命令。</summary>
    public static PageCommand SubmitTask { get; } = new(PageCommandKind.SubmitTask);

    /// <summary>提交页面表单的命令。</summary>
    public static PageCommand SubmitDraft { get; } = new(PageCommandKind.SubmitDraft);

    /// <summary>清理已完成与已终止任务的命令。</summary>
    public static PageCommand ClearSettled { get; } = new(PageCommandKind.ClearSettled);

    /// <summary>改任务标题的命令。</summary>
    public static PageCommand RenameTask { get; } = new(PageCommandKind.RenameTask);

    /// <summary>暂停任务的命令。</summary>
    public static PageCommand PauseTask { get; } = new(PageCommandKind.PauseTask);

    /// <summary>恢复任务的命令。</summary>
    public static PageCommand ResumeTask { get; } = new(PageCommandKind.ResumeTask);

    /// <summary>重新执行被阻塞节点的命令。</summary>
    public static PageCommand RerunBlocked { get; } = new(PageCommandKind.RerunBlocked);

    /// <summary>终止整个任务的命令。</summary>
    public static PageCommand StopTask { get; } = new(PageCommandKind.StopTask);

    /// <summary>停止单个执行的命令。</summary>
    public static PageCommand StopExecution { get; } = new(PageCommandKind.StopExecution);

    /// <summary>向会话发送一条消息的命令。</summary>
    public static PageCommand SendMessage { get; } = new(PageCommandKind.SendMessage);

    /// <summary>切换全局模型的命令。</summary>
    public static PageCommand SwitchModel { get; } = new(PageCommandKind.SwitchModel);

    /// <summary>切换会话模式的命令。</summary>
    public static PageCommand SwitchMode { get; } = new(PageCommandKind.SwitchMode);

    /// <summary>重命名会话的命令。</summary>
    public static PageCommand RenameSession { get; } = new(PageCommandKind.RenameSession);

    /// <summary>删除会话的命令。</summary>
    public static PageCommand DeleteSession { get; } = new(PageCommandKind.DeleteSession);

    /// <summary>新建会话的命令。</summary>
    public static PageCommand NewSession { get; } = new(PageCommandKind.NewSession);

    /// <summary>选择会话的命令。</summary>
    public static PageCommand SelectSession { get; } = new(PageCommandKind.SelectSession);

    /// <summary>导入流程文件的命令。</summary>
    public static PageCommand ImportFlow { get; } = new(PageCommandKind.ImportFlow);

    /// <summary>添加提供商的命令。</summary>
    public static PageCommand AddProvider { get; } = new(PageCommandKind.AddProvider);

    /// <summary>提交添加提供商表单的命令。</summary>
    public static PageCommand SubmitProvider { get; } = new(PageCommandKind.SubmitProvider);

    /// <summary>更换提供商凭据的命令。</summary>
    public static PageCommand SetProviderKey { get; } = new(PageCommandKind.SetProviderKey);

    /// <summary>删除提供商的命令。</summary>
    public static PageCommand RemoveProvider { get; } = new(PageCommandKind.RemoveProvider);

    /// <summary>注册模型的命令。</summary>
    public static PageCommand AddModel { get; } = new(PageCommandKind.AddModel);

    /// <summary>选择模型的命令。</summary>
    public static PageCommand SelectModel { get; } = new(PageCommandKind.SelectModel);

    /// <summary>注销模型的命令。</summary>
    public static PageCommand RemoveModel { get; } = new(PageCommandKind.RemoveModel);

    /// <summary>导出目录的命令。</summary>
    public static PageCommand ExportCatalog { get; } = new(PageCommandKind.ExportCatalog);

    /// <summary>导入目录的命令。</summary>
    public static PageCommand ImportCatalog { get; } = new(PageCommandKind.ImportCatalog);

    /// <summary>写入设置项新值的命令。</summary>
    public static PageCommand SetSetting { get; } = new(PageCommandKind.SetSetting);

    /// <summary>删除用户层设置项的命令。</summary>
    public static PageCommand ClearSetting { get; } = new(PageCommandKind.ClearSetting);
}