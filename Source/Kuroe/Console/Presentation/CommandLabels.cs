using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Console.Presentation;

/// <summary>页面上一条可用命令的标识。容器只按标识分派，不解释命令含义。</summary>
internal enum PageCommandKind
{
    /// <summary>回答任务里等待输入的节点。</summary>
    AnswerPending,

    /// <summary>一次批准任务里全部等待批准的节点。</summary>
    ApprovePending,

    /// <summary>提交任务。</summary>
    SubmitTask,

    /// <summary>清理已完成与已终止的任务。</summary>
    ClearSettled,

    /// <summary>改任务标题。</summary>
    RenameTask,

    /// <summary>暂停任务。</summary>
    PauseTask,

    /// <summary>恢复暂停的任务。</summary>
    ResumeTask,

    /// <summary>重新执行被阻塞的节点。</summary>
    RerunBlocked,

    /// <summary>终止整个任务。</summary>
    StopTask,

    /// <summary>停止单个执行。</summary>
    StopExecution,

    /// <summary>向会话发送一条消息。</summary>
    SendMessage,

    /// <summary>切换全局模型。</summary>
    SwitchModel,

    /// <summary>切换会话模式。</summary>
    SwitchMode,

    /// <summary>重命名会话。</summary>
    RenameSession,

    /// <summary>删除会话。</summary>
    DeleteSession,

    /// <summary>新建会话。</summary>
    NewSession,

    /// <summary>从会话列表选择一个会话。</summary>
    SelectSession,

    /// <summary>导入流程文件。</summary>
    ImportFlow,

    /// <summary>添加提供商。</summary>
    AddProvider,

    /// <summary>更换提供商凭据。</summary>
    SetProviderKey,

    /// <summary>删除提供商。</summary>
    RemoveProvider,

    /// <summary>注册模型。</summary>
    AddModel,

    /// <summary>选择模型。</summary>
    SelectModel,

    /// <summary>注销模型。</summary>
    RemoveModel,

    /// <summary>导出目录。</summary>
    ExportCatalog,

    /// <summary>导入目录。</summary>
    ImportCatalog,

    /// <summary>写入设置项的新值。</summary>
    SetSetting,

    /// <summary>删除用户层设置项。</summary>
    ClearSetting,
}

/// <summary>页命令文案的唯一来源：命令标识对应的菜单文案、点名标题与点名项、输入标题、确认标题与交付结果都只在这里出现。</summary>
internal static class CommandLabels
{
    /// <summary>回答待输入节点的菜单文案。</summary>
    public const string Answer = "回答等待输入的节点";

    /// <summary>一次批准全部待批准节点的菜单文案。</summary>
    public const string Approve = "批准全部待批准节点";

    /// <summary>提交任务的菜单文案。</summary>
    public const string Submit = "提交任务";

    /// <summary>清理已完成与已终止任务的菜单文案。</summary>
    public const string Clear = "清理已完成与已终止的任务";

    /// <summary>改任务标题的菜单文案。</summary>
    public const string Rename = "改任务标题";

    /// <summary>暂停任务的菜单文案。</summary>
    public const string Pause = "暂停任务";

    /// <summary>恢复任务的菜单文案。</summary>
    public const string Resume = "恢复任务";

    /// <summary>重新执行被阻塞节点的菜单文案。</summary>
    public const string Rerun = "重新执行被阻塞的节点";

    /// <summary>终止整个任务的菜单文案。</summary>
    public const string StopTask = "终止整个任务";

    /// <summary>停止单个执行的菜单文案。</summary>
    public const string StopExecution = "停止该执行";

    /// <summary>发送消息的菜单文案。</summary>
    public const string Send = "发送消息";

    /// <summary>切换模型的菜单文案。</summary>
    public const string SwitchModel = "切换模型";

    /// <summary>切换模式的菜单文案。</summary>
    public const string SwitchMode = "切换模式";

    /// <summary>重命名会话的菜单文案。</summary>
    public const string RenameSession = "重命名会话";

    /// <summary>删除会话的菜单文案。</summary>
    public const string DeleteSession = "删除会话";

    /// <summary>新建会话的菜单文案。</summary>
    public const string NewSession = "新建会话";

    /// <summary>从会话列表选择一个会话的菜单文案。</summary>
    public const string SelectSession = "选择一个会话";

    /// <summary>导入流程的菜单文案。</summary>
    public const string ImportFlow = "导入流程";

    /// <summary>添加提供商的菜单文案。</summary>
    public const string AddProvider = "添加提供商";

    /// <summary>更换提供商凭据的菜单文案。</summary>
    public const string SetProviderKey = "更换提供商凭据";

    /// <summary>删除提供商的菜单文案。</summary>
    public const string RemoveProvider = "删除提供商";

    /// <summary>注册模型的菜单文案。</summary>
    public const string AddModel = "注册模型";

    /// <summary>选择模型的菜单文案。</summary>
    public const string SelectModel = "选择模型";

    /// <summary>注销模型的菜单文案。</summary>
    public const string RemoveModel = "注销模型";

    /// <summary>导出目录的菜单文案。</summary>
    public const string ExportCatalog = "导出目录";

    /// <summary>导入目录的菜单文案。</summary>
    public const string ImportCatalog = "导入目录";

    /// <summary>写入设置项新值的菜单文案。</summary>
    public const string SetSetting = "写入新值";

    /// <summary>删除用户层设置项的菜单文案。</summary>
    public const string ClearSetting = "删除用户层设置";

    /// <summary>多个待输入节点时的点名标题。</summary>
    public const string Pick = "选择要回答的节点";

    /// <summary>回答输入的标题。</summary>
    public const string AnswerTitle = "回答等待输入的内容";

    /// <summary>选择流程的标题。</summary>
    public const string PickFlow = "选择流程";

    /// <summary>开始输入的标题。</summary>
    public const string StartInputTitle = "开始输入";

    /// <summary>改任务标题的输入标题。</summary>
    public const string RenameTitle = "输入新的任务标题";

    /// <summary>提交前再确认的标题。</summary>
    public const string ConfirmSubmit = "提交这个任务？";

    /// <summary>提交确认项。</summary>
    public const string ConfirmSubmitYes = "提交任务";

    /// <summary>提交保留现状项。</summary>
    public const string ConfirmSubmitNo = "取消提交";

    /// <summary>终止任务前再确认的标题。</summary>
    public const string ConfirmStopTask = "终止这个任务？";

    /// <summary>终止任务确认项。</summary>
    public const string ConfirmStopTaskYes = "确认终止整个任务";

    /// <summary>终止任务保留现状项。</summary>
    public const string ConfirmStopTaskNo = "返回，保留任务";

    /// <summary>发送消息的输入标题。</summary>
    public const string SendTitle = "输入要发送的消息";

    /// <summary>切换模型的选择标题。</summary>
    public const string PickModel = "选择模型";

    /// <summary>取消选择的菜单项文案。</summary>
    public const string PickModelNone = "取消选择模型";

    /// <summary>切换模式的选择标题。</summary>
    public const string PickMode = "选择模式";

    /// <summary>重命名会话的输入标题。</summary>
    public const string RenameSessionTitle = "输入新的会话标题";

    /// <summary>从会话列表选择会话的标题。</summary>
    public const string PickSession = "选择会话";

    /// <summary>删除会话前再确认的标题。</summary>
    public const string ConfirmDeleteSession = "删除这个会话？历史与存档会一并删除";

    /// <summary>删除会话确认项。</summary>
    public const string ConfirmDeleteSessionYes = "确认删除会话";

    /// <summary>删除会话保留现状项。</summary>
    public const string ConfirmDeleteSessionNo = "返回，保留会话";

    /// <summary>导入流程的输入标题。</summary>
    public const string ImportFlowTitle = "导入流程：输入文件路径";

    /// <summary>添加提供商的输入表标题。</summary>
    public const string AddProviderTitle = "添加提供商";

    /// <summary>提供商名称的输入标题。</summary>
    public const string ProviderNameTitle = "提供商名称";

    /// <summary>端点地址的输入标题。</summary>
    public const string ProviderEndpointTitle = "端点";

    /// <summary>新凭据的输入标题。</summary>
    public const string ProviderKeyTitle = "凭据";

    /// <summary>更换凭据的新凭据输入标题。</summary>
    public const string NewProviderKeyTitle = "新凭据";

    /// <summary>选择提供商的标题。</summary>
    public const string PickProvider = "选择提供商";

    /// <summary>删除提供商前再确认的标题。</summary>
    public const string ConfirmRemoveProvider = "删除这个提供商？";

    /// <summary>删除提供商确认项。</summary>
    public const string ConfirmRemoveProviderYes = "确认删除提供商";

    /// <summary>删除提供商保留现状项。</summary>
    public const string ConfirmRemoveProviderNo = "返回，保留提供商";

    /// <summary>注册模型的本地模型名输入标题。</summary>
    public const string ModelNameTitle = "本地模型名";

    /// <summary>注册模型的提供商模型名输入标题，空输入表示沿用本地模型名。</summary>
    public const string ProviderModelNameTitle = "提供商模型名，留空时用本地模型名，Esc 取消";

    /// <summary>注销模型前再确认的标题。</summary>
    public const string ConfirmRemoveModel = "注销这个模型？";

    /// <summary>注销模型确认项。</summary>
    public const string ConfirmRemoveModelYes = "确认注销模型";

    /// <summary>注销模型保留现状项。</summary>
    public const string ConfirmRemoveModelNo = "返回，保留模型";

    /// <summary>选择待注销模型的标题。</summary>
    public const string PickRemoveModel = "选择要注销的模型";

    /// <summary>导出目录的输入标题。</summary>
    public const string ExportTitle = "导出目录：输入文件路径";

    /// <summary>导入目录的输入标题。</summary>
    public const string ImportCatalogTitle = "导入目录：输入文件路径";

    /// <summary>写入设置新值的输入标题。</summary>
    public const string SetSettingTitle = "写入设置新值";

    /// <summary>删除用户层设置前再确认的标题。</summary>
    public const string ConfirmClearSetting = "删除该项的用户层设置？";

    /// <summary>删除用户层设置确认项。</summary>
    public const string ConfirmClearSettingYes = "确认删除用户层设置";

    /// <summary>删除用户层设置保留现状项。</summary>
    public const string ConfirmClearSettingNo = "返回，保留现状";

    /// <summary>命令标识对应的菜单文案。</summary>
    /// <param name="kind">命令标识。</param>
    public static string Of(PageCommandKind kind) => kind switch
    {
        PageCommandKind.ApprovePending => Approve,
        PageCommandKind.SubmitTask => Submit,
        PageCommandKind.ClearSettled => Clear,
        PageCommandKind.RenameTask => Rename,
        PageCommandKind.PauseTask => Pause,
        PageCommandKind.ResumeTask => Resume,
        PageCommandKind.RerunBlocked => Rerun,
        PageCommandKind.StopTask => StopTask,
        PageCommandKind.StopExecution => StopExecution,
        PageCommandKind.SendMessage => Send,
        PageCommandKind.SwitchModel => SwitchModel,
        PageCommandKind.SwitchMode => SwitchMode,
        PageCommandKind.RenameSession => RenameSession,
        PageCommandKind.DeleteSession => DeleteSession,
        PageCommandKind.NewSession => NewSession,
        PageCommandKind.SelectSession => SelectSession,
        PageCommandKind.ImportFlow => ImportFlow,
        PageCommandKind.AddProvider => AddProvider,
        PageCommandKind.SetProviderKey => SetProviderKey,
        PageCommandKind.RemoveProvider => RemoveProvider,
        PageCommandKind.AddModel => AddModel,
        PageCommandKind.SelectModel => SelectModel,
        PageCommandKind.RemoveModel => RemoveModel,
        PageCommandKind.ExportCatalog => ExportCatalog,
        PageCommandKind.ImportCatalog => ImportCatalog,
        PageCommandKind.SetSetting => SetSetting,
        PageCommandKind.ClearSetting => ClearSetting,
        _ => Answer,
    };

    /// <summary>交付成功后写出的结果文案。</summary>
    /// <param name="task">已交付的任务号。</param>
    public static string Delivered(TaskId task) => $"{task} 已交付，流程继续推进。";

    /// <summary>点名项文案：节点路径与提问，没有提问时只给节点路径。</summary>
    /// <param name="nodePath">待输入节点的路径。</param>
    /// <param name="question">该节点等待时的提问，可为空。</param>
    public static string PickItem(string nodePath, string? question) =>
        question is { Length: > 0 } text ? $"{nodePath} · {text}" : nodePath;
}