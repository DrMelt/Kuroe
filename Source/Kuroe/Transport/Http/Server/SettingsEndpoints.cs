using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>偏好设置路由：读取生效配置、写入设置与删除用户层设置。</summary>
internal static class SettingsEndpoints
{
    /// <summary>挂上设置路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session)
    {
        app.MapGet("/api/settings", async context =>
            await ServerHttp.WriteJson(
                context,
                TransportJson.Settings(
                    session.Settings.UserLayerFile,
                    session.Settings.Sections(),
                    session.Settings.Editable)));
        app.MapPut("/api/settings", async context =>
        {
            using JsonDocument body = await ServerHttp.ReadBody(context);
            JsonElement root = body.RootElement;
            ErrorOr<ChangeEffectView> changed = session.Settings.Change(
                ServerHttp.RequiredString(root, "path"),
                ServerHttp.RequiredString(root, "value"));
            if (changed.IsError)
            {
                await ServerHttp.WriteErrors(context, changed.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Effect(changed.Value));
        });
        app.MapDelete("/api/settings", async context =>
        {
            ErrorOr<ChangeEffectView> cleared = session.Settings.Clear(
                ServerHttp.RequiredQuery(context, "path"));
            if (cleared.IsError)
            {
                await ServerHttp.WriteErrors(context, cleared.ErrorsOrEmptyList);

                return;
            }

            await ServerHttp.WriteJson(context, TransportJson.Effect(cleared.Value));
        });
    }
}
