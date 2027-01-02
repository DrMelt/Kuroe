namespace Kuroe.Transport.Http.Protocol;

/// <summary>传输协议的操作名：由网络客户端与服务端共用，表达请求方法与路由形状。</summary>
public static class ProtocolOperations
{
    /// <summary>当前协议版本。</summary>
    public const string Version = "2";

    /// <summary>由方法与路径组成操作名。</summary>
    public static string Of(string method, string path) => $"{method} {path}";

    /// <summary>拆分操作名为方法与路径。</summary>
    public static bool TrySplit(string operation, out string method, out string path)
    {
        int space = operation.IndexOf(' ', StringComparison.Ordinal);
        if (space <= 0)
        {
            method = string.Empty;
            path = string.Empty;

            return false;
        }

        method = operation[..space];
        path = operation[(space + 1)..];

        return true;
    }

    /// <summary>握手。</summary>
    public static string Handshake => Of("GET", "/api/handshake");
    /// <summary>任务概要列表。</summary>
    public static string Tasks => Of("GET", "/api/tasks");
    /// <summary>在跑执行。</summary>
    public static string LiveExecutions => Of("GET", "/api/tasks/live");
    /// <summary>任务详情。</summary>
    public static string Task(string id) => Of("GET", $"/api/tasks/{id}");
    /// <summary>任务执行列表。</summary>
    public static string TaskExecutions(string id) => Of("GET", $"/api/tasks/{id}/executions");
    /// <summary>单个执行。</summary>
    public static string Execution(string id) => Of("GET", $"/api/executions/{id}");
    /// <summary>提交任务。</summary>
    public static string SubmitTask => Of("POST", "/api/tasks");
    /// <summary>暂停任务。</summary>
    public static string PauseTask(string id) => Of("POST", $"/api/tasks/{id}/pause");
    /// <summary>恢复任务。</summary>
    public static string ResumeTask(string id) => Of("POST", $"/api/tasks/{id}/resume");
    /// <summary>终止任务。</summary>
    public static string StopTask(string id) => Of("POST", $"/api/tasks/{id}/stop");
    /// <summary>改任务标题。</summary>
    public static string RenameTask(string id) => Of("POST", $"/api/tasks/{id}/rename");
    /// <summary>回答待输入节点。</summary>
    public static string AnswerTask(string id) => Of("POST", $"/api/tasks/{id}/answer");
    /// <summary>批准待批准节点。</summary>
    public static string ApproveTask(string id) => Of("POST", $"/api/tasks/{id}/approve");
    /// <summary>清理已收口任务。</summary>
    public static string ClearTasks => Of("POST", "/api/tasks/clear");
    /// <summary>停止执行。</summary>
    public static string StopExecution(string id) => Of("POST", $"/api/executions/{id}/stop");
    /// <summary>流程列表。</summary>
    public static string Flows => Of("GET", "/api/flows");
    /// <summary>重载流程库。</summary>
    public static string ReloadFlows => Of("POST", "/api/flows/reload");
    /// <summary>导入流程（服务端路径）。</summary>
    public static string ImportFlow => Of("POST", "/api/flows/import");
    /// <summary>导入流程内容，文件名进查询参数并保留原后缀。</summary>
    public static string ImportFlowContent(string fileName) =>
        Of("POST", $"/api/flows/import-content?fileName={Uri.EscapeDataString(fileName)}");
    /// <summary>会话列表。</summary>
    public static string Sessions => Of("GET", "/api/sessions");
    /// <summary>会话模式。</summary>
    public static string SessionModes => Of("GET", "/api/sessions/modes");
    /// <summary>新建会话。</summary>
    public static string CreateSession => Of("POST", "/api/sessions");
    /// <summary>当前会话。</summary>
    public static string ActiveSession => Of("GET", "/api/sessions/active");
    /// <summary>选择会话。</summary>
    public static string SelectSession(string id) => Of("POST", $"/api/sessions/{id}/select");
    /// <summary>切换模式。</summary>
    public static string SessionMode(string id) => Of("POST", $"/api/sessions/{id}/mode");
    /// <summary>修改会话工具清单。</summary>
    public static string SessionTools(string id) => Of("POST", $"/api/sessions/{id}/tools");
    /// <summary>重命名会话。</summary>
    public static string RenameSession(string id) => Of("POST", $"/api/sessions/{id}/rename");
    /// <summary>会话历史。</summary>
    public static string SessionHistory(string id) => Of("GET", $"/api/sessions/{id}/history");
    /// <summary>发送消息。</summary>
    public static string SendMessage(string id) => Of("POST", $"/api/sessions/{id}/send");
    /// <summary>删除会话。</summary>
    public static string DeleteSession(string id) => Of("DELETE", $"/api/sessions/{id}");
    /// <summary>目录。</summary>
    public static string Catalog => Of("GET", "/api/catalog");
    /// <summary>添加提供商。</summary>
    public static string AddProvider => Of("POST", "/api/catalog/providers");
    /// <summary>更换提供商凭据。</summary>
    public static string SetProviderKey(string provider) => Of("POST", $"/api/catalog/providers/{Uri.EscapeDataString(provider)}/key");
    /// <summary>删除提供商。</summary>
    public static string RemoveProvider(string provider) => Of("DELETE", $"/api/catalog/providers/{Uri.EscapeDataString(provider)}");
    /// <summary>注册模型。</summary>
    public static string AddModel => Of("POST", "/api/catalog/models");
    /// <summary>选择模型。</summary>
    public static string SelectModel(string model) => Of("POST", $"/api/catalog/models/{Uri.EscapeDataString(model)}/select");
    /// <summary>取消选择。</summary>
    public static string UnselectModel => Of("POST", "/api/catalog/models/unselect");
    /// <summary>注销模型。</summary>
    public static string RemoveModel(string model) => Of("DELETE", $"/api/catalog/models/{Uri.EscapeDataString(model)}");
    /// <summary>导出目录（服务端路径）。</summary>
    public static string ExportCatalog => Of("POST", "/api/catalog/export");
    /// <summary>下载目录内容。</summary>
    public static string DownloadCatalog => Of("GET", "/api/catalog/export-content");
    /// <summary>导入目录（服务端路径）。</summary>
    public static string ImportCatalog => Of("POST", "/api/catalog/import");
    /// <summary>上传目录内容，文件名进查询参数并保留原后缀。</summary>
    public static string ImportCatalogContent(string fileName) =>
        Of("POST", $"/api/catalog/import-content?fileName={Uri.EscapeDataString(fileName)}");
    /// <summary>设置。</summary>
    public static string Settings => Of("GET", "/api/settings");
    /// <summary>写入设置。</summary>
    public static string SetSetting => Of("PUT", "/api/settings");
    /// <summary>清除设置。</summary>
    public static string ClearSetting(string path) => Of("DELETE", $"/api/settings?path={Uri.EscapeDataString(path)}");
    /// <summary>工具。</summary>
    public static string Tools => Of("GET", "/api/tools");
    /// <summary>工具白名单的可选路径前缀。</summary>
    public static string ToolPrefixes => Of("GET", "/api/tools/prefixes");
    /// <summary>事件流。</summary>
    public static string Events => Of("GET", "/api/events");
}
