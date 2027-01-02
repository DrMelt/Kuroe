using Kuroe.Application.Contract;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>工具目录路由：全部可用工具条目与可写路径前缀。</summary>
internal static class ToolEndpoints
{
    /// <summary>挂上工具路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session)
    {
        app.MapGet("/api/tools", async context =>
            await ServerHttp.WriteJson(context, TransportJson.Tools(session.Tools.All())));
        app.MapGet("/api/tools/prefixes", async context =>
            await ServerHttp.WriteJson(context, TransportJson.ToolPrefixes(session.Tools.Prefixes())));
    }
}
