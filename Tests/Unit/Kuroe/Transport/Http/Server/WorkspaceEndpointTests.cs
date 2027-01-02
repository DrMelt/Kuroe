using System.Net;
using System.Text;
using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Model;
using Xunit;

namespace Kuroe.Transport.Http.Server.Tests;

/// <summary>流程、会话、目录、设置与工具路由：查询与维护动作转交给代码接口端口。</summary>
public sealed class WorkspaceEndpointTests
{
    private const string SettingsWrite = "Settings.Write";

    [Fact(DisplayName = "流程查询、重载与导入转交端口")]
    public async Task FlowRoutesForwardToPorts()
    {
        StubSession session = Session();
        session.Flows = new StubFlowTemplates(ServerSnapshots.Template("默认"));
        StubFlowLibrary library = new();
        session.Library = library;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument flows = await ReadJson(server, "/api/flows", HttpMethod.Get);
        Assert.Equal("默认", flows.RootElement[0].GetProperty("name").GetString());

        HttpResponseMessage reload = await server.PostAsync("/api/flows/reload", Body("{}"));
        Assert.Equal(HttpStatusCode.NoContent, reload.StatusCode);

        HttpResponseMessage imported = await server.PostAsync("/api/flows/import", Body("""{"source":"文件.flow.json"}"""));
        Assert.Equal(HttpStatusCode.OK, imported.StatusCode);
        using JsonDocument import = JsonDocument.Parse(await imported.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, import.RootElement.GetProperty("flows").GetInt32());
        Assert.Equal(3, import.RootElement.GetProperty("nodes").GetInt32());
        Assert.Equal("文件.flow.json", library.ImportedFile);
        Assert.Contains("reload", library.Calls);
    }

    [Fact(DisplayName = "握手写出协议版本、服务端时间、启动摘要与空告警")]
    public async Task HandshakeWritesVersionTimeAndSummary()
    {
        StubSession session = Session();
        session.Now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument handshake = await ReadJson(server, "/api/handshake", HttpMethod.Get);

        Assert.Equal("2", handshake.RootElement.GetProperty("version").GetString());
        Assert.Equal(session.Now.ToUnixTimeMilliseconds(), handshake.RootElement.GetProperty("serverTime").GetInt64());
        Assert.Equal("示例模型", handshake.RootElement.GetProperty("model").GetString());
        Assert.Equal(1, handshake.RootElement.GetProperty("providers").GetInt32());
        Assert.Equal(2, handshake.RootElement.GetProperty("models").GetInt32());
        Assert.Equal(3, handshake.RootElement.GetProperty("flows").GetInt32());
        Assert.Equal(4, handshake.RootElement.GetProperty("tools").GetInt32());
        Assert.Empty(handshake.RootElement.GetProperty("warnings").EnumerateArray());
        Assert.Empty(handshake.RootElement.GetProperty("recoveryFailures").EnumerateArray());
    }


    [Fact(DisplayName = "握手写出启动告警与恢复失败")]
    public async Task HandshakeWritesStartupWarningsAndRecoveryFailures()
    {
        StubSession session = Session();
        await using ServerHarness server = await ServerHarness.StartAsync(
            session,
            [Error.Validation("Stub.FlowWarning", "某流程只有一个实现可用。")],
            [Error.Failure(FlowErrorCodes.RecordRead, "读取存档失败。")]);

        using JsonDocument handshake = await ReadJson(server, "/api/handshake", HttpMethod.Get);

        JsonElement warning = handshake.RootElement.GetProperty("warnings")[0];
        Assert.Equal("Stub.FlowWarning", warning.GetProperty("code").GetString());
        Assert.Equal("某流程只有一个实现可用。", warning.GetProperty("description").GetString());
        JsonElement failure = handshake.RootElement.GetProperty("recoveryFailures")[0];
        Assert.Equal(FlowErrorCodes.RecordRead, failure.GetProperty("code").GetString());
    }

    [Fact(DisplayName = "内容上传保留复合后缀并把文件名交给流程库")]
    public async Task FlowImportContentKeepsCompoundSuffix()
    {
        StubSession session = Session();
        StubFlowLibrary library = new();
        session.Library = library;
        await using ServerHarness server = await ServerHarness.StartAsync(session);
        byte[] content = Encoding.UTF8.GetBytes("""{"flows":[]}""");

        using HttpResponseMessage response = await server.SendAsync(new HttpRequestMessage(
            HttpMethod.Post,
            "/api/flows/import-content?fileName=%E7%A4%BA%E4%BE%8B.flow.json")
        {
            Content = new ByteArrayContent(content),
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("示例.flow.json", library.ImportedFileName);
        Assert.Equal(content, library.ImportedContent);
    }

    [Fact(DisplayName = "内容上传的文件名不合法时返回 400 且不写临时文件")]
    public async Task ContentImportRejectsUnsafeFileName()
    {
        StubSession session = Session();
        StubFlowLibrary library = new();
        session.Library = library;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.SendAsync(new HttpRequestMessage(
            HttpMethod.Post,
            "/api/flows/import-content?fileName=..%2Fevil.flow.json")
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes("{}")),
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(FlowErrorCodes.RequestInvalid, await ErrorCode(response));
        Assert.DoesNotContain("import", library.Calls);
    }

    [Fact(DisplayName = "目录内容上传保留文件名，下载写出服务端导出的内容")]
    public async Task CatalogContentUploadsAndDownloads()
    {
        StubSession session = Session();
        StubCatalogPort catalog = new()
        {
            WriteExport = true,
            ExportedContent = """{"providers":[],"models":[]}""",
        };
        session.Catalog = catalog;
        await using ServerHarness server = await ServerHarness.StartAsync(session);
        byte[] content = Encoding.UTF8.GetBytes("""{"providers":[{"name":"p"}]}""");

        using HttpResponseMessage uploaded = await server.SendAsync(new HttpRequestMessage(
            HttpMethod.Post,
            "/api/catalog/import-content?fileName=catalog.json")
        {
            Content = new ByteArrayContent(content),
        });
        using HttpResponseMessage downloaded = await server.GetAsync("/api/catalog/export-content");

        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        Assert.Equal("catalog.json", catalog.ImportedFileName);
        Assert.Equal(Encoding.UTF8.GetString(content), catalog.ImportedContent);
        using JsonDocument uploadedBody = JsonDocument.Parse(
            await uploaded.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("catalog.json", uploadedBody.RootElement.GetProperty("source").GetString());
        Assert.Equal(HttpStatusCode.OK, downloaded.StatusCode);
        Assert.Equal("application/octet-stream", downloaded.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            catalog.ExportedContent,
            await downloaded.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "流程导入失败按错误种类折算状态码")]
    public async Task FlowImportFailureMapsStatusByErrorType()
    {
        StubSession session = Session();
        StubFlowLibrary library = new();
        library.ImportResults.Enqueue([Error.NotFound(FlowErrorCodes.FlowFormat, "流程文件不存在。")]);
        session.Library = library;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.PostAsync("/api/flows/import", Body("""{"source":"无"}"""));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(DisplayName = "会话列表、模式与当前会话查询")]
    public async Task SessionQueriesWriteTheirViews()
    {
        StubSession session = Session();
        StubAssistantSessions assistant = new();
        assistant.Sessions.Add(ServerSnapshots.Session());
        session.Assistant = assistant;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument sessions = await ReadJson(server, "/api/sessions", HttpMethod.Get);
        Assert.Equal("示例会话", sessions.RootElement[0].GetProperty("title").GetString());

        using JsonDocument modes = await ReadJson(server, "/api/sessions/modes", HttpMethod.Get);
        Assert.Equal("read", modes.RootElement[0].GetProperty("key").GetString());
        Assert.Equal("只读", modes.RootElement[0].GetProperty("label").GetString());

        HttpResponseMessage active = await server.GetAsync("/api/sessions/active");
        Assert.Equal(HttpStatusCode.NoContent, active.StatusCode);

        assistant.CurrentSession = ServerSnapshots.Session(title: "当前会话");
        using JsonDocument current = await ReadJson(server, "/api/sessions/active", HttpMethod.Get);
        Assert.Equal("当前会话", current.RootElement.GetProperty("title").GetString());
    }

    [Fact(DisplayName = "会话创建、选择、模式、改名、发送、删除与历史转交端口")]
    public async Task SessionRoutesForwardToTheAssistantPort()
    {
        StubSession session = Session();
        StubAssistantSessions assistant = new();
        session.Assistant = assistant;
        await using ServerHarness server = await ServerHarness.StartAsync(session);
        string id = new TaskId(1).Value;

        HttpResponseMessage created = await server.PostAsync("/api/sessions", Body("{}"));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/sessions/{id}/select", Body("{}"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/sessions/{id}/mode", Body("""{"mode":"edit"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/sessions/{id}/tools", Body("""{"tools":"file/read\nKuroeInfo"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/sessions/{id}/rename", Body("""{"title":"新名"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync($"/api/sessions/{id}/send", Body("""{"input":"你好"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.DeleteAsync($"/api/sessions/{id}")).StatusCode);
        using JsonDocument history = await ReadJson(server, $"/api/sessions/{id}/history", HttpMethod.Get);

        Assert.Equal(new TaskId(1), assistant.LastTask);
        Assert.Equal("edit", assistant.Mode);
        Assert.Equal("file/read\nKuroeInfo", assistant.Tools);
        Assert.Equal("新名", assistant.Renamed);
        Assert.Equal("你好", assistant.Sent);
        Assert.Equal(["create", "select", "selectMode", "changeTools", "rename", "send", "delete", "history"], assistant.Calls);
        Assert.True(history.RootElement.TryGetProperty("messages", out _));
    }

    [Fact(DisplayName = "会话工具清单不合法时按错误种类折算状态码")]
    public async Task SessionToolsFailureMapsByErrorType()
    {
        StubSession session = Session();
        StubAssistantSessions assistant = new()
        {
            CurrentSession = ServerSnapshots.Session(),
        };
        assistant.Results.Enqueue([Error.Validation("Dialogue.Tools", "工具路径 /bad 不合法。")]);
        session.Assistant = assistant;
        await using ServerHarness server = await ServerHarness.StartAsync(session);
        string id = new TaskId(1).Value;

        HttpResponseMessage response = await server.PostAsync(
            $"/api/sessions/{id}/tools",
            Body("""{"tools":"/bad"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Dialogue.Tools", await ErrorCode(response));
    }

    [Fact(DisplayName = "会话路由的任务号格式不合法返回 400")]
    public async Task SessionRoutesRejectMalformedIds()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();

        HttpResponseMessage select = await server.PostAsync("/api/sessions/坏/select", Body("{}"));
        HttpResponseMessage history = await server.GetAsync("/api/sessions/坏/history");
        HttpResponseMessage delete = await server.DeleteAsync("/api/sessions/坏");

        Assert.Equal(HttpStatusCode.BadRequest, select.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, history.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, delete.StatusCode);
    }

    [Fact(DisplayName = "目录查询与提供商维护动作转交端口")]
    public async Task CatalogProviderRoutesForward()
    {
        StubSession session = Session();
        StubCatalogPort catalog = new();
        session.Catalog = catalog;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument view = await ReadJson(server, "/api/catalog", HttpMethod.Get);
        Assert.Equal("提供商", view.RootElement.GetProperty("providers")[0].GetProperty("name").GetString());
        Assert.Equal("模型", view.RootElement.GetProperty("currentModel").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync("/api/catalog/providers", Body("""{"name":"p","endpoint":"https://e.invalid","credential":"k"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync("/api/catalog/providers/p/key", Body("""{"credential":"k2"}"""))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.DeleteAsync("/api/catalog/providers/p")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await server.PostAsync("/api/catalog/models", Body("""{"model":"m","provider":"p","providerModel":"上游"}"""))).StatusCode);

        Assert.Equal(["addProvider", "setProviderKey", "removeProvider", "addModel"], catalog.Calls);
        Assert.Equal(
            ["p", "https://e.invalid", "k", "p", "k2", "p", "m", "p", "上游"],
            catalog.Arguments);
    }

    [Fact(DisplayName = "模型选择、取消选择、注销、导出与导入转交端口")]
    public async Task CatalogModelRoutesForward()
    {
        StubSession session = Session();
        StubCatalogPort catalog = new()
        {
            SelectionEffect = new ChangeEffectView(false, true, false),
            RemovalEffect = new ChangeEffectView(true, false, false),
            RemovalFailures = [Error.Failure(SettingsWrite, "取消选择失败。")],
            Notes = ["说明"],
            Placeholders = ["p"],
        };
        session.Catalog = catalog;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument selected = await JsonResponse(server, "/api/catalog/models/m/select", HttpMethod.Post, "{}");
        Assert.True(selected.RootElement.GetProperty("changed").GetBoolean());
        Assert.True(selected.RootElement.GetProperty("invalidatesHistory").GetBoolean());

        using JsonDocument unselected = await JsonResponse(server, "/api/catalog/models/unselect", HttpMethod.Post, "{}");
        Assert.True(unselected.RootElement.GetProperty("invalidatesHistory").GetBoolean());

        using JsonDocument removed = await JsonResponse(server, "/api/catalog/models/m", HttpMethod.Delete, null);
        Assert.True(removed.RootElement.GetProperty("requiresRestart").GetBoolean());
        Assert.Equal(SettingsWrite, removed.RootElement.GetProperty("failures")[0].GetProperty("code").GetString());

        using JsonDocument exported = await JsonResponse(server, "/api/catalog/export", HttpMethod.Post, """{"target":"目录.json"}""");
        Assert.Equal("导出文件", exported.RootElement.GetProperty("path").GetString());

        using JsonDocument imported = await JsonResponse(server, "/api/catalog/import", HttpMethod.Post, """{"source":"目录.json"}""");
        Assert.Equal("目录.json", imported.RootElement.GetProperty("source").GetString());
        Assert.Equal("说明", imported.RootElement.GetProperty("notes")[0].GetString());
        Assert.Equal("p", imported.RootElement.GetProperty("placeholderProviders")[0].GetString());

        Assert.Equal(["selectModel", "unselectModel", "removeModel", "export", "import"], catalog.Calls);
    }

    [Fact(DisplayName = "目录路由参数转义后由服务端还原并转交端口")]
    public async Task CatalogRoutesRestoreEscapedNames()
    {
        StubSession session = Session();
        StubCatalogPort catalog = new();
        session.Catalog = catalog;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage select = await server.PostAsync(
            "/api/catalog/models/a%2Fb%3Fc%23d/select",
            Body("{}"));
        HttpResponseMessage remove = await server.DeleteAsync("/api/catalog/providers/a%2Fb");
        HttpResponseMessage percent = await server.PostAsync(
            "/api/catalog/models/a%25b/select",
            Body("{}"));
        HttpResponseMessage keyed = await server.PostAsync(
            "/api/catalog/providers/a%2Fb/key",
            Body("""{"credential":"k"}"""));

        Assert.Equal(HttpStatusCode.OK, select.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(HttpStatusCode.OK, percent.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, keyed.StatusCode);
        Assert.Equal(["a/b?c#d", "a/b", "a%b", "a/b", "k"], catalog.Arguments);
    }

    [Fact(DisplayName = "目录动作的错误按种类折算状态码")]
    public async Task CatalogErrorMapsByErrorType()
    {
        StubSession session = Session();
        StubCatalogPort catalog = new();
        catalog.Results.Enqueue([Error.NotFound("Catalog.ProviderNotFound", "提供商不存在。")]);
        catalog.Results.Enqueue([Error.Conflict("Catalog.ProviderInUse", "提供商仍被引用。")]);
        session.Catalog = catalog;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage missing = await server.PostAsync("/api/catalog/providers/缺/key", Body("""{"credential":"k"}"""));
        HttpResponseMessage inUse = await server.DeleteAsync("/api/catalog/providers/在用");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
    }

    [Fact(DisplayName = "设置查询给出用户层文件、各节与可写标记")]
    public async Task SettingsQueryWritesSectionsAndEditable()
    {
        StubSession session = Session();
        StubSettingsPort settings = new();
        settings.SettingSections.Add(new SettingSectionView(
            "Runtime",
            [
                new SettingEntryView("Runtime:LogLevel", "日志级别", "Warning", false, "级别"),
                new SettingEntryView("Runtime:Model", "模型", "示例模型", true, "模型名"),
            ]));
        settings.ReadOnlyPaths.Add("Runtime:Model");
        session.Settings = settings;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument view = await ReadJson(server, "/api/settings", HttpMethod.Get);
        Assert.Equal("用户层文件", view.RootElement.GetProperty("userLayerFile").GetString());
        JsonElement entries = view.RootElement.GetProperty("sections")[0].GetProperty("entries");
        Assert.True(entries[0].GetProperty("editable").GetBoolean());
        Assert.False(entries[1].GetProperty("editable").GetBoolean());
        Assert.True(entries[1].GetProperty("fromUserLayer").GetBoolean());
    }

    [Fact(DisplayName = "设置写入与删除转交端口并返回改动影响")]
    public async Task SettingsWriteAndClearForward()
    {
        StubSession session = Session();
        StubSettingsPort settings = new();
        session.Settings = settings;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument changed = await JsonResponse(server, "/api/settings", HttpMethod.Put, """{"path":"Runtime:LogLevel","value":"Debug"}""");
        Assert.True(changed.RootElement.GetProperty("requiresRestart").GetBoolean());

        using JsonDocument cleared = await JsonResponse(server, "/api/settings?path=Runtime:LogLevel", HttpMethod.Delete, null);
        Assert.True(cleared.RootElement.GetProperty("affectsNewDialogueSessions").GetBoolean());

        Assert.Equal(["set", "clear"], settings.Calls);
        Assert.Equal(["Runtime:LogLevel", "Debug", "Runtime:LogLevel"], settings.Arguments);
    }

    [Fact(DisplayName = "删除设置缺少路径参数返回 400 请求不合法")]
    public async Task ClearSettingRequiresPath()
    {
        await using ServerHarness server = await ServerHarness.StartAsync();

        HttpResponseMessage response = await server.DeleteAsync("/api/settings");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(FlowErrorCodes.RequestInvalid, error.RootElement.GetProperty("errors")[0].GetProperty("code").GetString());
    }

    [Fact(DisplayName = "设置写入失败按错误种类折算状态码")]
    public async Task SettingsFailureMapsByErrorType()
    {
        StubSession session = Session();
        StubSettingsPort settings = new();
        settings.Results.Enqueue([Error.Validation(FlowErrorCodes.SettingsNullValue, "值不能为 null。")]);
        session.Settings = settings;
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        HttpResponseMessage response = await server.PutAsync("/api/settings", Body("""{"path":"Runtime:LogLevel","value":"null"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(FlowErrorCodes.SettingsNullValue, await ErrorCode(response));
    }

    [Fact(DisplayName = "工具目录列出全部工具条目")]
    public async Task ToolsAreListed()
    {
        StubSession session = Session();
        session.Tools = new StubToolCatalog(new ToolCatalogEntry("file/ReadFile", "ReadFile", "读取文件", "path*", null))
        {
            PrefixList = ["mcp/files"],
        };
        await using ServerHarness server = await ServerHarness.StartAsync(session);

        using JsonDocument tools = await ReadJson(server, "/api/tools", HttpMethod.Get);
        using JsonDocument prefixes = await ReadJson(server, "/api/tools/prefixes", HttpMethod.Get);

        Assert.Equal("file/ReadFile", tools.RootElement[0].GetProperty("path").GetString());
        Assert.Equal("path*", tools.RootElement[0].GetProperty("parameters").GetString());
        Assert.Equal("mcp/files", prefixes.RootElement[0].GetString());
    }

    private static StubSession Session() => new(ServerSnapshots.EmptyReport, []);

    private static StringContent Body(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonDocument> ReadJson(
        ServerHarness server,
        string path,
        HttpMethod method)
    {
        using HttpRequestMessage request = new(method, path);
        using HttpResponseMessage response = await server.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, $"{method} {path} 返回 {(int)response.StatusCode}。");

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }



    private static async Task<JsonDocument> JsonResponse(
        ServerHarness server,
        string path,
        HttpMethod method,
        string? body)
    {
        using HttpRequestMessage request = new(method, path);
        if (body is not null)
        {
            request.Content = Body(body);
        }

        using HttpResponseMessage response = await server.SendAsync(request);
        string text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode, $"{method} {path} 返回 {(int)response.StatusCode}：{text}");

        return JsonDocument.Parse(text);
    }

    private static async Task<string?> ErrorCode(HttpResponseMessage response)
    {
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        return document.RootElement.GetProperty("errors")[0].GetProperty("code").GetString();
    }
}
