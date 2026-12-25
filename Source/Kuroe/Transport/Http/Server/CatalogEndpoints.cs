using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>模型与提供商目录路由：读取、提供商与模型维护、选择与取消选择、导出与导入。</summary>
internal static class CatalogEndpoints
{
    /// <summary>挂上目录路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session)
    {
        app.MapGet("/api/catalog", async context =>
            await ServerHttp.WriteJson(context, TransportJson.Catalog(session.Catalog.Read())));
        app.MapPost("/api/catalog/providers", async context =>
        {
            using JsonDocument body = await ServerHttp.ReadBody(context);
            JsonElement root = body.RootElement;

            await ServerHttp.WriteSuccess(context, session.Catalog.AddProvider(
                ServerHttp.RequiredString(root, "name"),
                ServerHttp.RequiredString(root, "endpoint"),
                ServerHttp.RequiredString(root, "credential")));
        });
        app.MapPost("/api/catalog/providers/{provider}/key", async (HttpContext context, string provider) =>
        {
            using JsonDocument body = await ServerHttp.ReadBody(context);

            await ServerHttp.WriteSuccess(context, session.Catalog.SetProviderKey(
                ServerHttp.RouteName(context, provider, 2),
                ServerHttp.RequiredString(body.RootElement, "credential")));
        });
        app.MapDelete("/api/catalog/providers/{provider}", async (HttpContext context, string provider) =>
            await ServerHttp.WriteSuccess(context, session.Catalog.RemoveProvider(ServerHttp.RouteName(context, provider, 1))));
        app.MapPost("/api/catalog/models", async context =>
        {
            using JsonDocument body = await ServerHttp.ReadBody(context);
            JsonElement root = body.RootElement;

            await ServerHttp.WriteSuccess(context, session.Catalog.AddModel(
                ServerHttp.RequiredString(root, "model"),
                ServerHttp.RequiredString(root, "provider"),
                ServerHttp.OptionalString(root, "providerModel")));
        });
        app.MapPost("/api/catalog/models/unselect", async context =>
        {
            ErrorOr<ModelSelectionView> unselected = session.Catalog.UnselectModel();
            if (unselected.IsError)
            {
                await ServerHttp.WriteErrors(context, unselected.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Selection(unselected.Value));
        });
        app.MapDelete("/api/catalog/models/{model}", async (HttpContext context, string model) =>
        {
            ErrorOr<ModelRemovalView> removed = session.Catalog.RemoveModel(ServerHttp.RouteName(context, model, 1));
            if (removed.IsError)
            {
                await ServerHttp.WriteErrors(context, removed.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Removal(removed.Value));
        });
        app.MapPost("/api/catalog/models/{model}/select", async (HttpContext context, string model) =>
        {
            ErrorOr<ModelSelectionView> selected = session.Catalog.SelectModel(ServerHttp.RouteName(context, model, 2));
            if (selected.IsError)
            {
                await ServerHttp.WriteErrors(context, selected.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Selection(selected.Value));
        });
        app.MapPost("/api/catalog/export", async context =>
        {
            using JsonDocument body = await ServerHttp.ReadBody(context);
            ErrorOr<string> exported = session.Catalog.Export(ServerHttp.RequiredString(body.RootElement, "target"));
            if (exported.IsError)
            {
                await ServerHttp.WriteErrors(context, exported.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Exported(exported.Value));
        });
        app.MapPost("/api/catalog/import", async context =>
        {
            using JsonDocument body = await ServerHttp.ReadBody(context);
            ErrorOr<CatalogImportView> imported = session.Catalog.Import(
                ServerHttp.RequiredString(body.RootElement, "source"));
            if (imported.IsError)
            {
                await ServerHttp.WriteErrors(context, imported.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.CatalogImported(imported.Value));
        });
    }
}
