using ErrorOr;
using Kuroe.Application;
using Kuroe.Application.Contract;
using Kuroe.Transport.Client.Contract;
using Kuroe.Transport.Http.Client;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Console;

using Kuroe.EventGateway.Configuration;
using Kuroe.EventGateway.Errors;
using Kuroe.EventGateway.Inbox;
using Kuroe.EventGateway.Processing;
using Kuroe.EventGateway.Webhook;
namespace Kuroe.EventGateway.Hosting;

/// <summary>事件入口的装配与运行：读取配置与密钥、装配收件箱与后台工作器、挂上路由并管理生命周期。</summary>
internal static class GatewayHost
{
    /// <summary>运行事件入口直到收到停止信号，返回 0；配置、地址或会话装配失败时返回非零。</summary>
    public static async Task<int> RunAsync(
        KuroeWorkspaceLayout paths,
        string url,
        string? serverUrl,
        string sourceDirectory,
        Func<string, string?> readEnvironment,
        IGatewayOutput output,
        CancellationToken cancellationToken = default)
    {
        Uri? remote = null;
        if (!string.IsNullOrWhiteSpace(serverUrl))
        {
            ErrorOr<Uri> address = ParseAddress(serverUrl);
            if (address.IsError)
            {
                output.Report(address.ErrorsOrEmptyList);

                return ExitCodes.Failure;
            }

            remote = address.Value;
        }

        ErrorOr<GatewayConfig> config = LoadConfig(paths, readEnvironment, output);
        if (config.IsError)
        {
            output.Report(config.ErrorsOrEmptyList);

            return ExitCodes.Failure;
        }

        GatewaySessionFactory sessions = new(
            (layout, source) => KuroeSessionHost.Start(layout, source),
            address => new KuroeNetworkClientSession(new HttpTransport(address)));
        GatewaySessionOpen opened = remote is null
            ? await sessions.OpenLocalAsync(paths, sourceDirectory, cancellationToken).ConfigureAwait(false)
            : await sessions.OpenRemoteAsync(remote, cancellationToken).ConfigureAwait(false);
        if (opened is GatewaySessionOpen.Rejected rejected)
        {
            output.Hint(rejected.Warnings);
            output.Report(rejected.Errors);

            return ExitCodes.Failure;
        }

        if (opened is GatewaySessionOpen.Failed failed)
        {
            output.Report(failed.Errors);

            return ExitCodes.Failure;
        }

        GatewaySessionOpen.Opened connected = (GatewaySessionOpen.Opened)opened;
        output.Hint(connected.Warnings);
        output.Report(connected.RecoveryFailures);
        await using IClientSession session = connected.Session;
        GatewayClient client = new(session);
        EventInbox inbox = new(GatewayPaths.InboxDirectory(paths));
        TimeProvider time = TimeProvider.System;
        EventProcessor processor = new(config.Value, inbox, client);
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [$"--urls={url}"],
        });
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(ConfigureConsole);
        builder.Services.Configure<ConsoleLoggerOptions>(
            options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddSingleton(readEnvironment);
        await using WebApplication app = builder.Build();
        using EventWorker worker = new(inbox, processor, TimeSpan.FromSeconds(1), app.Logger);
        GatewayEndpoints.Configure(app, config.Value, inbox, worker, time);
        await using CancellationTokenRegistration registration = cancellationToken.Register(app.Lifetime.StopApplication);
        try
        {
            await app.StartAsync(cancellationToken).ConfigureAwait(false);
            worker.Start();
            await app.WaitForShutdownAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await worker.StopAsync().ConfigureAwait(false);
        }

        return ExitCodes.Success;
    }

    private static ErrorOr<GatewayConfig> LoadConfig(
        KuroeWorkspaceLayout paths,
        Func<string, string?> readEnvironment,
        IGatewayOutput output)
    {
        string file = GatewayPaths.ConfigFile(paths);
        if (!File.Exists(file))
        {
            return [GatewayErrors.ConfigInvalid($"事件配置不存在：{file}")];
        }

        ErrorOr<GatewayConfig> config = GatewayConfigLoader.Load(file);
        if (config.IsError)
        {
            return config;
        }

        foreach (SourceConfig source in config.Value.Sources.Values)
        {
            if (string.IsNullOrEmpty(readEnvironment(source.SecretEnvironment)))
            {
                output.Hint([GatewayErrors.SecretMissing(source.Name, source.SecretEnvironment)]);
            }
        }

        return config;
    }

    private static ErrorOr<Uri> ParseAddress(string text)
    {
        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? address)
            || address.Scheme is not ("http" or "https"))
        {
            return [GatewayErrors.ServerAddressInvalid(text)];
        }

        return address;
    }

    private static void ConfigureConsole(SimpleConsoleFormatterOptions options)
    {
        options.SingleLine = true;
        options.TimestampFormat = "HH:mm:ss ";
        options.ColorBehavior = LoggerColorBehavior.Disabled;
    }
}
