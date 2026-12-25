using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Transport.Http.Protocol;

namespace Kuroe.Transport.Http.Server;

/// <summary>流程与目录的内容上传下载：客户端选择本地文件后上传内容，导出下载内容由客户端写回本地路径。</summary>
internal static class ContentEndpoints
{
    /// <summary>挂上内容传输路由。</summary>
    public static void Map(WebApplication app, IKuroeSession session)
    {
        ILogger logger = app.Logger;
        app.MapPost("/api/flows/import-content", async context =>
        {
            ErrorOr<string> fileName = RequestedFileName(context);
            if (fileName.IsError)
            {
                await ServerHttp.WriteErrors(context, fileName.ErrorsOrEmptyList);

                return;
            }

            byte[] content = await ReadBytesAsync(context);
            string directory = TempDirectory();
            string temp = Path.Combine(directory, fileName.Value);
            try
            {
                await File.WriteAllBytesAsync(temp, content, context.RequestAborted);
                ErrorOr<FlowImportView> imported = session.Library.Import(temp);
                if (imported.IsError)
                {
                    await ServerHttp.WriteErrors(context, imported.ErrorsOrEmptyList);

                    return;
                }

                await ServerHttp.WriteJson(context, TransportJson.Imported(imported.Value));
            }
            finally
            {
                TryDelete(logger, directory);
            }
        });
        app.MapPost("/api/catalog/import-content", async context =>
        {
            ErrorOr<string> fileName = RequestedFileName(context);
            if (fileName.IsError)
            {
                await ServerHttp.WriteErrors(context, fileName.ErrorsOrEmptyList);

                return;
            }

            byte[] content = await ReadBytesAsync(context);
            string directory = TempDirectory();
            string temp = Path.Combine(directory, fileName.Value);
            try
            {
                await File.WriteAllBytesAsync(temp, content, context.RequestAborted);
                ErrorOr<CatalogImportView> imported = session.Catalog.Import(temp);
                if (imported.IsError)
                {
                    await ServerHttp.WriteErrors(context, imported.ErrorsOrEmptyList);

                    return;
                }

                await ServerHttp.WriteJson(
                    context,
                    TransportJson.CatalogImported(imported.Value with { Source = fileName.Value }));
            }
            finally
            {
                TryDelete(logger, directory);
            }
        });
        app.MapGet("/api/catalog/export-content", async context =>
        {
            string directory = TempDirectory();
            string temp = Path.Combine(directory, "catalog.json");
            try
            {
                ErrorOr<string> exported = session.Catalog.Export(temp);
                if (exported.IsError)
                {
                    await ServerHttp.WriteErrors(context, exported.ErrorsOrEmptyList);

                    return;
                }

                byte[] content = await File.ReadAllBytesAsync(temp, context.RequestAborted);
                context.Response.ContentType = "application/octet-stream";
                await context.Response.Body.WriteAsync(content, context.RequestAborted);
            }
            finally
            {
                TryDelete(logger, directory);
            }
        });
    }

    private static async Task<byte[]> ReadBytesAsync(HttpContext context)
    {
        using MemoryStream buffer = new();
        await context.Request.Body.CopyToAsync(buffer, context.RequestAborted);
        return buffer.ToArray();
    }

    /// <summary>取客户端给出的原文件名并校验为单个文件名的相对名字，保留全部后缀。</summary>
    private static ErrorOr<string> RequestedFileName(HttpContext context)
    {
        string name = context.Request.Query["fileName"].ToString();

        return ContentFileNames.IsValid(name) ? name : [ServerErrors.InvalidFileName()];
    }

    private static string TempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"kuroe-{Path.GetRandomFileName()}");
        Directory.CreateDirectory(directory);

        return directory;
    }

    private static void TryDelete(ILogger logger, string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ServerLog.TempCleanupFailed(logger, directory, ex);
        }
    }
}
