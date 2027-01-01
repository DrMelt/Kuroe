using System.Net;
using System.Text;
using System.Text.Json;
using ErrorOr;
using Kuroe.Application.Model;
using Kuroe.TestSupport;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

using Kuroe.EventGateway.Configuration;
using Kuroe.EventGateway.Errors;
using Kuroe.EventGateway.Hosting;
using Kuroe.EventGateway.Inbox;
using Kuroe.EventGateway.Processing;
using Kuroe.EventGateway.Webhook;
namespace Kuroe.EventGateway.Tests;

/// <summary>配置、验签、收件箱、规则与事件处理的分层行为。</summary>
public sealed class EventGatewayTests : IDisposable
{
    private const string Secret = "top-secret";
    private const string ValidGitHubPayload = """
        {
          "action": "opened",
          "repository": { "full_name": "DrMelt/Kuroe" },
          "pull_request": { "number": 42, "title": "示例" }
        }
        """;

    private readonly string _root = FixedTestRoot.Reset("event-gateway-tests");

    public void Dispose() => FixedTestRoot.Remove("event-gateway-tests");

    [Fact(DisplayName = "合法 GitHub 事件写入收件箱并返回 202")]
    public async Task ValidGitHubEventIsStoredAndAccepted()
    {
        GatewayConfig config = Config();
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(config, inbox);
        byte[] body = Encoding.UTF8.GetBytes(ValidGitHubPayload);

        HttpResponseMessage response = await app.SendAsync("github", body, new Dictionary<string, string>
        {
            ["X-GitHub-Delivery"] = "delivery-1",
            ["X-GitHub-Event"] = "pull_request",
            ["X-Hub-Signature-256"] = Sign(Secret, body),
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        EventReceipt receipt = Assert.Single(inbox.Pending().Value);
        Assert.Equal("delivery-1", receipt.DeliveryId);
        Assert.Equal("pull_request", receipt.EventType);
        Assert.Equal("opened", receipt.Action);
        Assert.Equal("DrMelt/Kuroe", receipt.Repository);
    }

    [Fact(DisplayName = "签名错误返回 401 且不写入收件箱")]
    public async Task InvalidSignatureIsRejected()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(Config(), inbox);
        byte[] body = Encoding.UTF8.GetBytes(ValidGitHubPayload);

        HttpResponseMessage response = await app.SendAsync("github", body, new Dictionary<string, string>
        {
            ["X-GitHub-Delivery"] = "delivery-1",
            ["X-GitHub-Event"] = "pull_request",
            ["X-Hub-Signature-256"] = "sha256=00",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(inbox.Pending().Value);
    }

    [Fact(DisplayName = "同一投递重复到达只写入一次")]
    public async Task DuplicateDeliveryIsIdempotent()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(Config(), inbox);
        byte[] body = Encoding.UTF8.GetBytes(ValidGitHubPayload);
        Dictionary<string, string> headers = new()
        {
            ["X-GitHub-Delivery"] = "delivery-1",
            ["X-GitHub-Event"] = "pull_request",
            ["X-Hub-Signature-256"] = Sign(Secret, body),
        };

        HttpResponseMessage first = await app.SendAsync("github", body, headers);
        HttpResponseMessage second = await app.SendAsync("github", body, headers);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Single(inbox.Pending().Value);
    }

    [Fact(DisplayName = "GitLab 令牌正确时写入收件箱")]
    public async Task ValidGitLabEventIsStored()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(Config(), inbox);
        byte[] body = Encoding.UTF8.GetBytes("""
            { "project": { "path_with_namespace": "group/project" } }
            """);

        HttpResponseMessage response = await app.SendAsync("gitlab", body, new Dictionary<string, string>
        {
            ["X-Gitlab-Event-UUID"] = "uuid-1",
            ["X-Gitlab-Event"] = "Push Hook",
            ["X-Gitlab-Token"] = Secret,
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        EventReceipt receipt = Assert.Single(inbox.Pending().Value);
        Assert.Equal("Push Hook", receipt.EventType);
        Assert.Equal("group/project", receipt.Repository);
        Assert.Equal("push", receipt.Action);
    }

    [Fact(DisplayName = "Forgejo 正确签名时写入收件箱")]
    public async Task ValidForgejoEventIsStored()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(Config(), inbox);
        byte[] body = Encoding.UTF8.GetBytes("""
            {
              "action": "opened",
              "repository": { "full_name": "acme/app" },
              "pull_request": { "number": 8, "title": "示例" }
            }
            """);

        HttpResponseMessage response = await app.SendAsync("forgejo", body, new Dictionary<string, string>
        {
            ["X-Forgejo-Delivery"] = "forgejo-1",
            ["X-Forgejo-Event"] = "pull_request",
            ["X-Forgejo-Signature"] = SignRaw(Secret, body),
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        EventReceipt receipt = Assert.Single(inbox.Pending().Value);
        Assert.Equal("forgejo", receipt.Source);
        Assert.Equal("forgejo-1", receipt.DeliveryId);
        Assert.Equal("pull_request", receipt.EventType);
        Assert.Equal("opened", receipt.Action);
        Assert.Equal("acme/app", receipt.Repository);
    }

    [Fact(DisplayName = "Gitea 正确签名时写入收件箱")]
    public async Task ValidGiteaEventIsStored()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(Config(), inbox);
        byte[] body = Encoding.UTF8.GetBytes("""
            {
              "action": "opened",
              "repository": { "full_name": "acme/app" },
              "pull_request": { "number": 8, "title": "示例" }
            }
            """);

        HttpResponseMessage response = await app.SendAsync("gitea", body, new Dictionary<string, string>
        {
            ["X-Gitea-Delivery"] = "gitea-1",
            ["X-Gitea-Event"] = "pull_request",
            ["X-Gitea-Signature"] = SignRaw(Secret, body),
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        EventReceipt receipt = Assert.Single(inbox.Pending().Value);
        Assert.Equal("gitea", receipt.Source);
        Assert.Equal("gitea-1", receipt.DeliveryId);
        Assert.Equal("opened", receipt.Action);
        Assert.Equal("acme/app", receipt.Repository);
    }

    [Fact(DisplayName = "Gitea 推送载荷缺少 action 时按事件类型回退动作")]
    public async Task GiteaPushWithoutActionUsesEventTypeAsAction()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(Config(), inbox);
        byte[] body = Encoding.UTF8.GetBytes("""
            {
              "repository": { "full_name": "acme/app" }
            }
            """);

        HttpResponseMessage response = await app.SendAsync("gitea", body, new Dictionary<string, string>
        {
            ["X-Gitea-Delivery"] = "gitea-2",
            ["X-Gitea-Event"] = "push",
            ["X-Gitea-Signature"] = SignRaw(Secret, body),
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        EventReceipt receipt = Assert.Single(inbox.Pending().Value);
        Assert.Equal("gitea", receipt.Source);
        Assert.Equal("push", receipt.EventType);
        Assert.Equal("push", receipt.Action);
        Assert.Equal("acme/app", receipt.Repository);
    }

    [Fact(DisplayName = "超过上限的请求体返回 400 且不写入")]
    public async Task OversizedPayloadIsRejected()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(Config(), inbox);
        byte[] body = new byte[GatewayEndpoints.MaxPayloadBytes + 1];
        Dictionary<string, string> headers = new()
        {
            ["X-GitHub-Delivery"] = "big-1",
            ["X-GitHub-Event"] = "push",
            ["X-Hub-Signature-256"] = Sign(Secret, body),
        };

        HttpResponseMessage response = await app.SendAsync("github", body, headers);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(inbox.Pending().Value);
    }

    [Fact(DisplayName = "配置解析整体校验并一次给出全部错误")]
    public void ConfigLoaderReportsAllErrors()
    {
        ErrorOr<GatewayConfig> config = GatewayConfigLoader.Parse("""
            {
              "Sources": {
                "unknown": {},
                "github": {
                  "Rules": [
                    { "Name": "坏规则" }
                  ]
                }
              }
            }
            """);

        Assert.True(config.IsError);
        List<Error> errors = config.ErrorsOrEmptyList;
        Assert.Contains(errors, error => error.Code == GatewayErrorCodes.ConfigInvalid);
        Assert.True(errors.Count >= 3);
    }

    [Fact(DisplayName = "规则按事件、动作与仓库匹配并渲染输入模板")]
    public void RuleMatchesAndRendersInputs()
    {
        GatewayConfig config = Config();
        NormalizedEvent normalized = new(
            "github",
            "delivery-1",
            "pull_request",
            "opened",
            "DrMelt/Kuroe",
            TestTime.At,
            ValidGitHubPayload);

        TriggerRule? rule = RuleMatcher.Match(config.FindSource("github")!, normalized);
        Assert.NotNull(rule);
        ErrorOr<IReadOnlyDictionary<string, string>> inputs = RuleMatcher.Render(rule!, normalized);

        Assert.False(inputs.IsError);
        Assert.Equal("DrMelt/Kuroe", inputs.Value["仓库"]);
        Assert.Equal("42", inputs.Value["PR"]);
        Assert.Equal("opened", inputs.Value["动作"]);
    }

    [Fact(DisplayName = "GitHub ping 事件只确认接收不写入收件箱")]
    public async Task GitHubPingIsAcceptedWithoutInboxEntry()
    {
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        await using GatewayTestApp app = await GatewayTestApp.StartAsync(Config(), inbox);
        byte[] body = Encoding.UTF8.GetBytes("""{"zen":"x","hook_id":1}""");

        HttpResponseMessage response = await app.SendAsync("github", body, new Dictionary<string, string>
        {
            ["X-GitHub-Delivery"] = "delivery-ping",
            ["X-GitHub-Event"] = "ping",
            ["X-Hub-Signature-256"] = Sign(Secret, body),
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(inbox.Pending().Value);
    }

    [Fact(DisplayName = "载荷中的非法路径字符与缺失字段不使渲染抛异常")]
    public void RenderHandlesMissingFieldsAndArbitraryPaths()
    {
        GatewayConfig config = GatewayConfigLoader.Parse("""
            {
              "Sources": {
                "github": {
                  "SecretEnvironment": "SECRET",
                  "Rules": [
                    {
                      "Name": "模板",
                      "Event": "*",
                      "Flow": "审查",
                      "Inputs": { "值": "$event.a..b.0" }
                    }
                  ]
                }
              }
            }
            """).Value;
        NormalizedEvent normalized = new(
            "github",
            "delivery-1",
            "push",
            null,
            "DrMelt/Kuroe",
            TestTime.At,
            """{"a":{"b":["x"]}}""");

        TriggerRule rule = Assert.Single(config.FindSource("github")!.Rules);
        ErrorOr<IReadOnlyDictionary<string, string>> rendered = RuleMatcher.Render(rule, normalized);

        Assert.False(rendered.IsError);
        Assert.Equal("x", rendered.Value["值"]);
    }

    [Fact(DisplayName = "模板引用缺失字段时处理失败且不提交任务")]
    public async Task MissingTemplateFieldFailsWithoutSubmitting()
    {
        GatewayConfig config = GatewayConfigLoader.Parse("""
            {
              "Sources": {
                "github": {
                  "SecretEnvironment": "SECRET",
                  "Rules": [
                    {
                      "Name": "缺失字段",
                      "Event": "pull_request",
                      "Flow": "审查",
                      "Inputs": { "编号": "$event.pull_request.missing" }
                    }
                  ]
                }
              }
            }
            """).Value;
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        inbox.Add(new NormalizedEvent(
            "github",
            "delivery-1",
            "pull_request",
            "opened",
            "DrMelt/Kuroe",
            TestTime.At,
            ValidGitHubPayload));
        StubClientSession session = new([Flow("审查", "graph")]);
        EventProcessor processor = new(config, inbox, new GatewayClient(session));

        ErrorOr<Success> processed = await processor.ProcessAsync(inbox.Pending().Value[0], TestContext.Current.CancellationToken);

        Assert.False(processed.IsError);
        EventReceipt receipt = InboxReceipt(inbox, "delivery-1");
        Assert.Equal("failed", receipt.Status);
        Assert.Contains("missing", receipt.Detail ?? string.Empty, StringComparison.Ordinal);
        Assert.Empty(session.Submitted);
    }

    [Fact(DisplayName = "匹配规则时向服务端提交任务并回写任务号")]
    public async Task MatchingRuleSubmitsTask()
    {
        GatewayConfig config = GatewayConfigLoader.Parse("""
            {
              "Sources": {
                "github": {
                  "SecretEnvironment": "SECRET",
                  "Rules": [
                    {
                      "Name": "提交",
                      "Event": "pull_request",
                      "Action": "opened",
                      "Repository": "DrMelt/Kuroe",
                      "Flow": "审查",
                      "Implementation": "graph",
                      "Inputs": { "仓库": "$repository", "PR": "$event.pull_request.number" }
                    }
                  ]
                }
              }
            }
            """).Value;
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        inbox.Add(new NormalizedEvent(
            "github",
            "delivery-1",
            "pull_request",
            "opened",
            "DrMelt/Kuroe",
            TestTime.At,
            ValidGitHubPayload));
        StubClientSession session = new([Flow("审查", "graph")]);
        EventProcessor processor = new(config, inbox, new GatewayClient(session));

        ErrorOr<Success> processed = await processor.ProcessAsync(inbox.Pending().Value[0], TestContext.Current.CancellationToken);

        Assert.False(processed.IsError);
        EventReceipt receipt = InboxReceipt(inbox, "delivery-1");
        Assert.Equal("processed", receipt.Status);
        Assert.Equal("0123456789abcdef0123456789abcdef", receipt.TaskId);
        (FlowTemplateView flow, StartInputs inputs) = Assert.Single(session.Submitted);
        Assert.Equal("审查", flow.Name);
        Assert.Equal("graph", flow.Implementation.Value);
        Assert.Equal("42", inputs.Text(new PortName("PR")));
    }

    [Fact(DisplayName = "没有匹配规则时回执记为忽略且不提交任务")]
    public async Task UnmatchedEventIsIgnored()
    {
        GatewayConfig config = Config();
        EventInbox inbox = new(Path.Combine(_root, "inbox"));
        inbox.Add(new NormalizedEvent(
            "github",
            "delivery-2",
            "push",
            null,
            "DrMelt/Kuroe",
            TestTime.At,
            "{}"));
        StubClientSession session = new([Flow("审查", "graph")]);
        EventProcessor processor = new(config, inbox, new GatewayClient(session));

        await processor.ProcessAsync(inbox.Pending().Value[0], TestContext.Current.CancellationToken);

        Assert.Equal("ignored", InboxReceipt(inbox, "delivery-2").Status);
        Assert.Empty(session.Submitted);
    }

    [Fact(DisplayName = "命令树解析工作目录、地址与服务端地址")]
    public async Task CommandLineParsesOptions()
    {
        string? directory = null;
        string? url = null;
        string? server = null;
        System.CommandLine.RootCommand root = GatewayCommandLine.Build((d, u, s) =>
        {
            directory = d;
            url = u;
            server = s;

            return Task.FromResult(ExitCodes.Success);
        }, GatewayCommandLine.DefaultUrl);

        await root.Parse(["-d", "工作", "--url", "http://127.0.0.1:7000", "--server", "http://127.0.0.1:7001"])
            .InvokeAsync(
                new System.CommandLine.InvocationConfiguration { Output = new StringWriter() },
                TestContext.Current.CancellationToken);

        Assert.Equal("工作", directory);
        Assert.Equal("http://127.0.0.1:7000", url);
        Assert.Equal("http://127.0.0.1:7001", server);
    }

    private static FlowTemplateView Flow(string name, string implementation) =>
        new(name, null, [], [], [], new FlowImplementation(implementation));

    private static GatewayConfig Config() =>
        GatewayConfigLoader.Parse("""
            {
              "Sources": {
                "github": {
                  "SecretEnvironment": "KUROE_GITHUB_WEBHOOK_SECRET",
                  "Rules": [
                    {
                      "Name": "审查",
                      "Event": "pull_request",
                      "Action": "opened",
                      "Repository": "DrMelt/Kuroe",
                      "Flow": "审查",
                      "Implementation": "graph",
                      "Inputs": {
                        "仓库": "$repository",
                        "PR": "$event.pull_request.number",
                        "动作": "$action"
                      }
                    }
                  ]
                },
                "gitlab": {
                  "SecretEnvironment": "KUROE_GITLAB_WEBHOOK_SECRET",
                  "Rules": [
                    {
                      "Name": "推送",
                      "Event": "Push Hook",
                      "Flow": "构建",
                      "Implementation": "graph"
                    }
                  ]
                },
                "forgejo": {
                  "SecretEnvironment": "KUROE_FORGEJO_WEBHOOK_SECRET",
                  "Rules": [
                    {
                      "Name": "Forgejo 审查",
                      "Event": "pull_request",
                      "Action": "opened",
                      "Flow": "审查",
                      "Implementation": "graph"
                    }
                  ]
                },
                "gitea": {
                  "SecretEnvironment": "KUROE_GITEA_WEBHOOK_SECRET",
                  "Rules": [
                    {
                      "Name": "Gitea 审查",
                      "Event": "pull_request",
                      "Action": "opened",
                      "Flow": "审查",
                      "Implementation": "graph"
                    }
                  ]
                }
              }
            }
            """).Value;

    private static EventReceipt InboxReceipt(EventInbox inbox, string deliveryId)
    {
        string file = Path.Combine(inbox.Directory, $"github-{deliveryId}.json");
        string text = File.ReadAllText(file);
        using JsonDocument document = JsonDocument.Parse(text);
        JsonElement root = document.RootElement;
        return new EventReceipt(
            root.GetProperty("id").GetString()!,
            root.GetProperty("source").GetString()!,
            root.GetProperty("delivery").GetString()!,
            root.GetProperty("event").GetString()!,
            root.GetProperty("action").GetString(),
            root.GetProperty("repository").GetString(),
            DateTimeOffset.Parse(root.GetProperty("receivedAt").GetString()!, System.Globalization.CultureInfo.InvariantCulture),
            root.GetProperty("status").GetString()!,
            root.GetProperty("detail").GetString(),
            root.GetProperty("raw").GetString()!,
            root.GetProperty("task").GetString());
    }

    private static string Sign(string secret, byte[] body) =>
        "sha256=" + SignRaw(secret, body);

    private static string SignRaw(string secret, byte[] body) =>
        Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret),
            body)).ToLowerInvariant();
}

/// <summary>事件入口的进程内测试宿主：挂上路由，提供带请求头的发送辅助与替换环境。</summary>
internal sealed class GatewayTestApp : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly EventWorker _worker;

    private GatewayTestApp(WebApplication app, HttpClient client, EventWorker worker)
    {
        _app = app;
        Client = client;
        _worker = worker;
    }

    public HttpClient Client { get; }

    public static async Task<GatewayTestApp> StartAsync(
        GatewayConfig config,
        EventInbox inbox,
        TimeProvider? time = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<Func<string, string?>>(_ => name => name switch
        {
            "KUROE_GITHUB_WEBHOOK_SECRET" => "top-secret",
            "KUROE_GITLAB_WEBHOOK_SECRET" => "top-secret",
            "KUROE_FORGEJO_WEBHOOK_SECRET" => "top-secret",
            "KUROE_GITEA_WEBHOOK_SECRET" => "top-secret",
            _ => null,
        });
        WebApplication app = builder.Build();
        EventWorker worker = new(
            inbox,
            new EventProcessor(config, inbox, new GatewayClient(new StubClientSession())),
            TimeSpan.FromHours(1),
            app.Logger);
        GatewayEndpoints.Configure(app, config, inbox, worker, time ?? TestTime.Clock());
        await app.StartAsync(TestContext.Current.CancellationToken);

        return new GatewayTestApp(app, app.GetTestClient(), worker);
    }

    public Task<HttpResponseMessage> SendAsync(
        string source,
        byte[] body,
        IReadOnlyDictionary<string, string> headers)
    {
        HttpRequestMessage request = new(HttpMethod.Post, $"/api/hooks/{source}")
        {
            Content = new ByteArrayContent(body),
        };
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        foreach ((string name, string value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return Client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync(TestContext.Current.CancellationToken);
        await _app.DisposeAsync();
        _worker.Dispose();
    }
}
