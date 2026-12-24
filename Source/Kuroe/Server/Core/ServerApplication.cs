using Kuroe.Application.Contract;

namespace Kuroe.Server;

/// <summary>网络接口的宿主：装配中间件与全部路由，启动监听并等待停止。</summary>
internal static class ServerApplication
{
    /// <summary>在会话上运行网络接口直到收到停止信号，返回 0。</summary>
    public static async Task<int> RunAsync(IKuroeSession session, string url)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [$"--urls={url}"],
        });
        ServerLogging.ConfigureWeb(builder);
        await using WebApplication app = builder.Build();
        Configure(app, session);
        await app.RunAsync();

        return ExitCodes.Success;
    }

    /// <summary>挂上请求异常处理与全部路由，供宿主与测试共用。</summary>
    public static void Configure(WebApplication app, IKuroeSession session)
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

        app.MapGet("/api/summary", async context =>
            await ServerHttp.WriteJson(context, JsonText.Summary(session.Summary)));
        TaskEndpoints.Map(app, session);
        FlowEndpoints.Map(app, session);
        SessionEndpoints.Map(app, session);
        CatalogEndpoints.Map(app, session);
        SettingsEndpoints.Map(app, session);
        ToolEndpoints.Map(app, session);
        EventEndpoints.Map(app, session);
    }
}
