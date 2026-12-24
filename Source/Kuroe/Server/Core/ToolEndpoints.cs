using Kuroe.Application.Contract;

namespace Kuroe.Server;

/// <summary>工具目录路由：全部可用工具条目。</summary>
internal static class ToolEndpoints
{
    /// <summary>挂上工具路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session) =>
        app.MapGet("/api/tools", async context =>
            await ServerHttp.WriteJson(context, JsonText.Tools(session.Tools.All())));
}
