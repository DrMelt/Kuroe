namespace Kuroe.Presentation.Contract;

/// <summary>页面上一条可用命令的标识。容器只按标识分派，不解释命令含义。</summary>
public enum PageCommandKind
{
    /// <summary>回答任务里等待输入的节点。</summary>
    AnswerPending,

    /// <summary>一次批准任务里全部等待批准的节点。</summary>
    ApprovePending,

    /// <summary>提交任务。</summary>
    SubmitTask,

    /// <summary>提交页面表单。</summary>
    SubmitDraft,

    /// <summary>清理已完成与已终止的任务。</summary>
    ClearSettled,

    /// <summary>改任务标题。</summary>
    RenameTask,

    /// <summary>暂停任务。</summary>
    PauseTask,

    /// <summary>恢复暂停的任务。</summary>
    ResumeTask,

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

    /// <summary>修改会话的工具清单。</summary>
    ChangeTools,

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

    /// <summary>提交添加提供商表单。</summary>
    SubmitProvider,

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
