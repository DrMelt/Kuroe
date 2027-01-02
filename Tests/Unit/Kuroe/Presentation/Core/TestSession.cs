using Kuroe.Transport.Client.Contract;
using Kuroe.Transport.Client.Local;
using Kuroe.Application.Contract;

namespace Kuroe.Presentation.Tests;

/// <summary>测试用会话替身：各端口可单独替换，未给出时使用空替身。页面内容来源只读它。</summary>
internal static class TestSession
{
    /// <summary>按给出的端口装配一个会话。</summary>
    public static IClientSession Of(
        ITaskReader? tasks = null,
        DateTimeOffset? now = null,
        IAssistantSessions? assistant = null,
        IFlowTemplates? flows = null,
        IFlowLibraryPort? library = null,
        IToolCatalog? tools = null,
        ICatalogPort? catalog = null,
        ISettingsPort? settings = null)
    {
        StubSession session = new(() => new TaskLoadReport([], [], []), []);
        if (tasks is not null) session.Tasks = tasks;
        if (now is not null) session.Now = now.Value;
        if (assistant is not null) session.Assistant = assistant;
        if (flows is not null) session.Flows = flows;
        if (library is not null) session.Library = library;
        if (tools is not null) session.Tools = tools;
        if (catalog is not null) session.Catalog = catalog;
        if (settings is not null) session.Settings = settings;

        return new LocalKuroeClientSession(session, []);
    }
}

/// <summary>测试用客户端会话构造：以代码接口替身装配本地客户端会话。</summary>
internal static class TestClient
{
    /// <summary>按给出的端口替身装配客户端会话。</summary>
    public static IClientSession Of(
        IPendingDelivery? delivery = null,
        ITaskActionPort? actions = null,
        IFlowTemplates? flows = null,
        IFlowLibraryPort? library = null,
        IAssistantSessions? assistant = null,
        IToolCatalog? tools = null,
        ICatalogPort? catalog = null,
        ISettingsPort? settings = null)
    {
        StubSession session = new(() => new TaskLoadReport([], [], []), []);
        if (delivery is not null) session.Delivery = delivery;
        if (actions is not null) session.Actions = actions;
        if (flows is not null) session.Flows = flows;
        if (library is not null) session.Library = library;
        if (assistant is not null) session.Assistant = assistant;
        if (tools is not null) session.Tools = tools;
        if (catalog is not null) session.Catalog = catalog;
        if (settings is not null) session.Settings = settings;

        return new LocalKuroeClientSession(session, []);
    }
}
