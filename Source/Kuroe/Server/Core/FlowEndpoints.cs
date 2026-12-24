using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Contract;

namespace Kuroe.Server;

/// <summary>流程路由：模板清单、重载与导入。</summary>
internal static class FlowEndpoints
{
    /// <summary>挂上流程路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session)
    {
        app.MapGet("/api/flows", async context =>
            await ServerHttp.WriteJson(context, JsonText.Flows(session.Flows.All())));
        app.MapPost("/api/flows/reload", async context =>
            await ServerHttp.WriteSuccess(context, session.Library.Reload()));
        app.MapPost("/api/flows/import", async context =>
        {
            using JsonDocument body = await ServerHttp.ReadBody(context);
            ErrorOr<FlowImportView> imported = session.Library.Import(
                ServerHttp.RequiredString(body.RootElement, "source"));
            if (imported.IsError)
            {
                await ServerHttp.WriteErrors(context, imported.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, JsonText.Imported(imported.Value));
        });
    }
}
