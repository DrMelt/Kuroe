using ErrorOr;
using Kuroe.Application.Model;

namespace Kuroe.Transport.Client.Contract;

/// <summary>客户端与服务的连接状态。</summary>
public enum ClientConnectionState
{
    /// <summary>尚未连接。</summary>
    Disconnected,

    /// <summary>正在建立连接。</summary>
    Connecting,

    /// <summary>已连接。</summary>
    Connected,

    /// <summary>连接中断，正在重连。</summary>
    Reconnecting,

    /// <summary>没有服务器后端：本地工作目录直接承载。</summary>
    Serverless,
}

/// <summary>连接状态变化。</summary>
public sealed record ClientConnectionChange(ClientConnectionState State, string? Message = null);

/// <summary>客户端启动结果：启动摘要、告警、启动恢复失败的说明与服务端当前时刻。</summary>
public sealed record ClientStartup(
    StartupSummary Summary,
    IReadOnlyList<Error> Warnings,
    IReadOnlyList<Error> RecoveryFailures,
    DateTimeOffset ServerTime);

/// <summary>传输层的统一客户端接口：面向显示的客户端会话，任务、流程、对话、目录、设置与工具能力的统一异步入口。</summary>
public interface IClientSession : IAsyncDisposable
{
    /// <summary>任务查询端口。</summary>
    IClientTasks Tasks { get; }

    /// <summary>任务动作端口。</summary>
    IClientTaskActions Actions { get; }

    /// <summary>等待交付端口。</summary>
    IClientPendingDelivery Delivery { get; }

    /// <summary>内置助手会话端口。</summary>
    IClientDialogue Dialogue { get; }

    /// <summary>流程模板与流程库端口。</summary>
    IClientFlows Flows { get; }

    /// <summary>目录端口。</summary>
    IClientCatalog Catalog { get; }

    /// <summary>设置端口。</summary>
    IClientSettings Settings { get; }

    /// <summary>工具端口。</summary>
    IClientTools Tools { get; }

    /// <summary>启动摘要，连接前取本地装配结果，连接后取服务端握手结果。</summary>
    StartupSummary Summary { get; }

    /// <summary>当前时刻，网络实现按服务端时间校准。</summary>
    DateTimeOffset Now { get; }

    /// <summary>当前连接状态。</summary>
    ClientConnectionState Connection { get; }

    /// <summary>连接状态变化。</summary>
    event Action<ClientConnectionChange>? ConnectionChanged;

    /// <summary>需要重新读取当前页面与会话历史：重连成功或事件断档时触发。</summary>
    event Action? ResyncRequired;

    /// <summary>后台通知到达。</summary>
    event Action<ExecutionNotice>? NoticeReceived;

    /// <summary>任务状态变化。</summary>
    event Action<TaskId>? TaskChanged;

    /// <summary>会话流式更新。</summary>
    event Action<DialogueStreamUpdate>? StreamChanged;

    /// <summary>一轮后台对话结束。</summary>
    event Action<DialogueTurnArrival>? TurnCompleted;

    /// <summary>建立连接并取启动结果；失败时返回连接错误。</summary>
    Task<ErrorOr<ClientStartup>> ConnectAsync(CancellationToken cancellationToken = default);
}

/// <summary>客户端任务查询端口。</summary>
public interface IClientTasks
{
    /// <summary>全部任务概要。</summary>
    Task<ErrorOr<IReadOnlyList<TaskSummary>>> SummariesAsync(CancellationToken cancellationToken = default);

    /// <summary>按任务号取任务快照。</summary>
    Task<ErrorOr<TaskSnapshot>> FindAsync(TaskId id, CancellationToken cancellationToken = default);

    /// <summary>按完整键或末尾短键取任务快照。</summary>
    Task<ErrorOr<TaskSnapshot>> FindByReferenceAsync(string reference, CancellationToken cancellationToken = default);

    /// <summary>在跑执行。</summary>
    Task<ErrorOr<IReadOnlyList<ExecutionSnapshot>>> LiveExecutionsAsync(CancellationToken cancellationToken = default);
}

/// <summary>客户端任务动作端口。</summary>
public interface IClientTaskActions
{
    /// <summary>提交任务。</summary>
    Task<ErrorOr<TaskSnapshot>> SubmitAsync(FlowTemplateView flow, StartInputs inputs, CancellationToken cancellationToken = default);

    /// <summary>暂停任务。</summary>
    Task<ErrorOr<Success>> PauseAsync(TaskId task, CancellationToken cancellationToken = default);

    /// <summary>恢复任务。</summary>
    Task<ErrorOr<Success>> ResumeTaskAsync(TaskId task, CancellationToken cancellationToken = default);

    /// <summary>终止任务。</summary>
    Task<ErrorOr<Success>> StopTaskAsync(TaskId task, CancellationToken cancellationToken = default);

    /// <summary>改任务标题。</summary>
    Task<ErrorOr<Success>> RenameAsync(TaskId task, string title, CancellationToken cancellationToken = default);

    /// <summary>清理已收口任务。</summary>
    Task<ErrorOr<IReadOnlyList<TaskId>>> ClearSettledAsync(CancellationToken cancellationToken = default);

    /// <summary>停止单个执行。</summary>
    Task<ErrorOr<Success>> StopExecutionAsync(ExecutionId execution, CancellationToken cancellationToken = default);
}

/// <summary>客户端等待交付端口。</summary>
public interface IClientPendingDelivery
{
    /// <summary>回答待输入节点。</summary>
    Task<ErrorOr<Success>> AnswerAsync(TaskId task, string nodePath, string answer, CancellationToken cancellationToken = default);

    /// <summary>批准全部待批准节点。</summary>
    Task<ErrorOr<Success>> ApproveAsync(TaskId task, CancellationToken cancellationToken = default);
}

/// <summary>客户端助手会话端口。</summary>
public interface IClientDialogue
{
    /// <summary>当前会话。</summary>
    Task<ErrorOr<SessionView?>> ActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>全部会话。</summary>
    Task<ErrorOr<IReadOnlyList<SessionView>>> AllAsync(CancellationToken cancellationToken = default);

    /// <summary>可切换模式。</summary>
    Task<ErrorOr<IReadOnlyList<SessionModeView>>> ModesAsync(CancellationToken cancellationToken = default);

    /// <summary>新建会话。</summary>
    Task<ErrorOr<SessionView>> CreateAsync(CancellationToken cancellationToken = default);

    /// <summary>选择当前会话。</summary>
    Task<ErrorOr<Success>> SwitchSessionAsync(TaskId id, CancellationToken cancellationToken = default);

    /// <summary>切换会话模式，并把工具清单重置为该模式的默认白名单。</summary>
    Task<ErrorOr<Success>> ChangeModeAsync(TaskId id, string modeKey, CancellationToken cancellationToken = default);

    /// <summary>修改会话的工具清单，每行或逗号分隔一个工具路径，下一轮生效。</summary>
    Task<ErrorOr<Success>> ChangeToolsAsync(TaskId id, string tools, CancellationToken cancellationToken = default);

    /// <summary>改会话标题。</summary>
    Task<ErrorOr<Success>> RenameAsync(TaskId id, string title, CancellationToken cancellationToken = default);

    /// <summary>读取历史。</summary>
    Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id, CancellationToken cancellationToken = default);

    /// <summary>发送一轮输入。</summary>
    Task<ErrorOr<Success>> SendAsync(TaskId id, string input, CancellationToken cancellationToken = default);

    /// <summary>删除会话。</summary>
    Task<ErrorOr<Success>> DeleteAsync(TaskId id, CancellationToken cancellationToken = default);
}

/// <summary>客户端流程端口。</summary>
public interface IClientFlows
{
    /// <summary>全部流程模板。</summary>
    Task<ErrorOr<IReadOnlyList<FlowTemplateView>>> AllAsync(CancellationToken cancellationToken = default);

    /// <summary>重新读取流程库。</summary>
    Task<ErrorOr<Success>> ReloadAsync(CancellationToken cancellationToken = default);

    /// <summary>按客户端文件路径导入流程；网络实现上传文件内容。</summary>
    Task<ErrorOr<FlowImportView>> ImportAsync(string source, CancellationToken cancellationToken = default);

    /// <summary>按内容导入流程；内容来自客户端文件读取。</summary>
    Task<ErrorOr<FlowImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default);
}

/// <summary>客户端目录端口。</summary>
public interface IClientCatalog
{
    /// <summary>读取目录。</summary>
    Task<ErrorOr<CatalogView>> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>新增提供商。</summary>
    Task<ErrorOr<Success>> AddProviderAsync(string name, string endpoint, string credential, CancellationToken cancellationToken = default);

    /// <summary>更换提供商凭据。</summary>
    Task<ErrorOr<Success>> SetProviderKeyAsync(string provider, string credential, CancellationToken cancellationToken = default);

    /// <summary>删除提供商。</summary>
    Task<ErrorOr<Success>> RemoveProviderAsync(string provider, CancellationToken cancellationToken = default);

    /// <summary>注册模型。</summary>
    Task<ErrorOr<Success>> AddModelAsync(string model, string provider, string providerModel, CancellationToken cancellationToken = default);

    /// <summary>选择模型。</summary>
    Task<ErrorOr<ModelSelectionView>> SelectModelAsync(string model, CancellationToken cancellationToken = default);

    /// <summary>取消选择。</summary>
    Task<ErrorOr<ModelSelectionView>> UnselectModelAsync(CancellationToken cancellationToken = default);

    /// <summary>注销模型。</summary>
    Task<ErrorOr<ModelRemovalView>> RemoveModelAsync(string model, CancellationToken cancellationToken = default);

    /// <summary>导出目录到客户端目标路径。</summary>
    Task<ErrorOr<string>> ExportAsync(string target, CancellationToken cancellationToken = default);

    /// <summary>导出目录内容，由调用方保存到客户端本地路径。</summary>
    Task<ErrorOr<byte[]>> ExportContentAsync(CancellationToken cancellationToken = default);

    /// <summary>按客户端文件路径导入目录；网络实现上传文件内容。</summary>
    Task<ErrorOr<CatalogImportView>> ImportAsync(string source, CancellationToken cancellationToken = default);

    /// <summary>按内容导入目录；内容来自客户端文件读取。</summary>
    Task<ErrorOr<CatalogImportView>> ImportContentAsync(string fileName, byte[] content, CancellationToken cancellationToken = default);
}

/// <summary>客户端设置端口。</summary>
public interface IClientSettings
{
    /// <summary>用户层配置文件路径。</summary>
    string UserLayerFile { get; }

    /// <summary>读取全部配置节。</summary>
    Task<ErrorOr<IReadOnlyList<SettingSectionView>>> SectionsAsync(CancellationToken cancellationToken = default);

    /// <summary>写入设置。</summary>
    Task<ErrorOr<ChangeEffectView>> ChangeAsync(string path, string value, CancellationToken cancellationToken = default);

    /// <summary>清除用户层设置。</summary>
    Task<ErrorOr<ChangeEffectView>> ClearAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>该路径是否已在用户层设置。</summary>
    Task<ErrorOr<bool>> FromUserLayerAsync(string path, CancellationToken cancellationToken = default);
}

/// <summary>客户端工具端口。</summary>
public interface IClientTools
{
    /// <summary>全部工具条目。</summary>
    Task<ErrorOr<IReadOnlyList<ToolCatalogEntry>>> AllAsync(CancellationToken cancellationToken = default);

    /// <summary>没有静态定义但可写入白名单的路径前缀，按声明顺序（已配置 MCP 服务）。</summary>
    Task<ErrorOr<IReadOnlyList<string>>> PrefixesAsync(CancellationToken cancellationToken = default);
}
