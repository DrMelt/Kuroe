using Kuroe.Application.Model;
using ErrorOr;

namespace Kuroe.Application.Contract;

/// <summary>模型与提供商目录的代码接口。</summary>
public interface ICatalogPort
{
    /// <summary>目录当前快照。</summary>
    CatalogView Read();

    /// <summary>新增提供商。</summary>
    ErrorOr<Success> AddProvider(string name, string endpoint, string credential);

    /// <summary>更换提供商凭据。</summary>
    ErrorOr<Success> SetProviderKey(string provider, string credential);

    /// <summary>删除提供商。</summary>
    ErrorOr<Success> RemoveProvider(string provider);

    /// <summary>把模型注册到提供商。</summary>
    ErrorOr<Success> AddModel(string model, string provider, string providerModel);

    /// <summary>选择已注册的模型。</summary>
    ErrorOr<ModelSelectionView> SelectModel(string model);

    /// <summary>取消选择。</summary>
    ErrorOr<ModelSelectionView> UnselectModel();

    /// <summary>从目录注销模型。</summary>
    ErrorOr<ModelRemovalView> RemoveModel(string model);

    /// <summary>导出脱敏目录，返回写入的绝对路径。</summary>
    ErrorOr<string> Export(string target);

    /// <summary>合并导入目录。</summary>
    ErrorOr<CatalogImportView> Import(string source);
}

/// <summary>流程库的维护入口。</summary>
public interface IFlowLibraryPort
{
    /// <summary>按文件路径安装节点库或流程文件。</summary>
    ErrorOr<FlowImportView> Import(string source);

    /// <summary>重新读取全部流程文件并装配。</summary>
    ErrorOr<Success> Reload();
}

/// <summary>流程模板目录的只读入口。</summary>
public interface IFlowTemplates
{
    /// <summary>全部流程模板，按流程库顺序。</summary>
    IReadOnlyList<FlowTemplateView> All();
}

/// <summary>生效配置的代码接口。</summary>
public interface ISettingsPort
{
    /// <summary>用户层偏好文件的绝对路径。</summary>
    string UserLayerFile { get; }

    /// <summary>各配置节各设置项的生效值与来源。</summary>
    IReadOnlyList<SettingSectionView> Sections();

    /// <summary>该路径能否按用户层写入。</summary>
    bool Editable(string path);

    /// <summary>该路径是否已在用户层设置。</summary>
    bool FromUserLayer(string path);

    /// <summary>写入该设置并立即生效。</summary>
    ErrorOr<ChangeEffectView> Change(string path, string value);

    /// <summary>删除用户层设置。</summary>
    ErrorOr<ChangeEffectView> Clear(string path);
}

/// <summary>全部可用工具的只读入口。</summary>
public interface IToolCatalog
{
    /// <summary>全部工具条目，按声明顺序。</summary>
    IReadOnlyList<ToolCatalogEntry> All();

    /// <summary>没有静态工具定义但可写入工具白名单的路径前缀，按声明顺序（已配置 MCP 服务）；不进入工具页。</summary>
    IReadOnlyList<string> Prefixes();
}

/// <summary>等待型节点的交付端口。</summary>
public interface IPendingDelivery
{
    /// <summary>回答一个待输入节点；节点路径为空时回答唯一的待输入节点，多个时必须点名。</summary>
    ErrorOr<Success> Answer(TaskId task, string nodePath, string answer);

    /// <summary>一次批准全部待批准节点。</summary>
    ErrorOr<Success> Approve(TaskId task);
}

/// <summary>任务动作端口。</summary>
public interface ITaskActionPort
{
    /// <summary>按流程模板与开始输入提交任务。</summary>
    ErrorOr<TaskSnapshot> Submit(FlowTemplateView flow, StartInputs inputs);

    /// <summary>暂停任务。</summary>
    ErrorOr<Success> Pause(TaskId task);

    /// <summary>恢复暂停的任务。</summary>
    ErrorOr<Success> ResumeTask(TaskId task);

    /// <summary>终止整个任务。</summary>
    ErrorOr<Success> StopTask(TaskId task);

    /// <summary>改任务标题。</summary>
    ErrorOr<Success> Rename(TaskId task, string title);

    /// <summary>清理已完成与已终止的任务。</summary>
    ErrorOr<IReadOnlyList<TaskId>> ClearSettled();

    /// <summary>停止单个执行。</summary>
    ErrorOr<Success> StopExecution(ExecutionId execution);
}
