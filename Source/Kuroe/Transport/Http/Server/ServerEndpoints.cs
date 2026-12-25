using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>网络接口的端点装配：挂上请求异常处理与全部路由，启动监听并等待停止。</summary>
public static class ServerEndpoints
{
    /// <summary>在会话上运行网络接口直到收到停止信号，返回 0。</summary>
    public static Task<int> RunAsync(IKuroeSession session, string url) =>
        RunAsync(session, url, [], []);

    /// <summary>在会话上运行网络接口，握手中附带启动告警与恢复失败的说明。</summary>
    public static Task<int> RunAsync(
        IKuroeSession session,
        string url,
        IReadOnlyList<Error> warnings,
        IReadOnlyList<Error> recoveryFailures) =>
        RunAsync(session, url, warnings, recoveryFailures, null);

    /// <summary>在会话上运行网络接口，握手中附带启动告警与恢复失败的说明，并在构建宿主前应用调用方配置。</summary>
    public static async Task<int> RunAsync(
        IKuroeSession session,
        string url,
        IReadOnlyList<Error> warnings,
        IReadOnlyList<Error> recoveryFailures,
        Action<WebApplicationBuilder>? configure)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [$"--urls={url}"],
        });
        configure?.Invoke(builder);
        await using WebApplication app = builder.Build();
        Configure(app, session, warnings, recoveryFailures);
        await app.RunAsync();

        return 0;
    }

    /// <summary>挂上请求异常处理与全部路由，供宿主与测试共用。</summary>
    public static void Configure(WebApplication app, IKuroeSession session) =>
        Configure(app, session, [], []);

    /// <summary>挂上请求异常处理与全部路由，握手中附带启动告警与恢复失败的说明。</summary>
    public static void Configure(
        WebApplication app,
        IKuroeSession session,
        IReadOnlyList<Error> warnings,
        IReadOnlyList<Error> recoveryFailures)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (RequestException exception)
            {
                await ServerHttp.WriteErrors(context, exception.Errors);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                ServerLog.RequestFailed(app.Logger, exception);
                await ServerHttp.WriteErrors(context, [ServerErrors.Internal()]);
            }
        });

        app.MapGet("/api/handshake", async context =>
            await ServerHttp.WriteJson(
                context,
                TransportJson.Handshake(
                    ProtocolOperations.Version,
                    session.Now,
                    session.Summary,
                    warnings,
                    recoveryFailures)));
        app.MapGet("/api/summary", async context =>
            await ServerHttp.WriteJson(context, TransportJson.Summary(session.Summary)));
        TaskEndpoints.Map(app, session);
        FlowEndpoints.Map(app, session);
        SessionEndpoints.Map(app, session);
        CatalogEndpoints.Map(app, session);
        SettingsEndpoints.Map(app, session);
        ToolEndpoints.Map(app, session);
        ContentEndpoints.Map(app, session);
        EventEndpoints.Map(app, session);
    }
}
