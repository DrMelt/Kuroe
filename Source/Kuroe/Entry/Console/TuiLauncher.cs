using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Http.Client;
using Kuroe.Transport.Client.Contract;
using Kuroe.Transport.Client.Local;

namespace Kuroe.Console;

/// <summary>全屏终端的启动器：串起判定、解析、装配客户端会话、连接、界面与收口，把每一步的失败映射为 stderr 输出与退出码。</summary>
/// <param name="output">stderr 写出端口。</param>
/// <param name="interactive">终端能否读键盘，判定先于一切。</param>
/// <param name="resolveDirectory">工作目录解析端口。</param>
/// <param name="assembleLocal">本地会话装配工厂，解析成功且未指定远程地址时调用。</param>
/// <param name="recovery">启动恢复失败的输出端口。</param>
/// <param name="createShell">界面工厂，接收客户端会话与启动提示，在连接之后才调用。</param>
internal sealed class TuiLauncher(
    TuiOutput output,
    Func<bool> interactive,
    Func<string?, ErrorOr<KuroeWorkspaceLayout>> resolveDirectory,
    Func<KuroeWorkspaceLayout, KuroeSessionStartup> assembleLocal,
    TuiRecovery recovery,
    Func<IClientSession, IReadOnlyList<Error>, ITuiShell> createShell)
{
    /// <summary>进入全屏界面并给出退出码。</summary>
    /// <param name="workDirectory">工作目录。</param>
    /// <param name="remoteUrl">远程服务端地址，为空时使用本地代码核心。</param>
    public async Task<int> RunAsync(string? workDirectory, string? remoteUrl = null)
    {
        try
        {
            if (!interactive())
            {
                output.Report([Error.Failure(
                    TuiErrorCodes.NotInteractive,
                    "需要可交互的终端，输入或输出被重定向。")]);

                return ExitCodes.Failure;
            }

            if (remoteUrl is { Length: > 0 })
            {
                if (RemoteAddress(remoteUrl) is not { } address)
                {
                    output.Report([Error.Validation(
                        TuiErrorCodes.InvalidRemote,
                        $"远端地址不合法：{remoteUrl}。地址须是 http 或 https 的绝对地址。")]);

                    return ExitCodes.Failure;
                }

                return await RunRemoteAsync(address).ConfigureAwait(false);
            }

            ErrorOr<KuroeWorkspaceLayout> paths = resolveDirectory(workDirectory);
            if (paths.IsError)
            {
                output.Report(paths.ErrorsOrEmptyList);

                return ExitCodes.Failure;
            }

            KuroeSessionStartup startup = assembleLocal(paths.Value);
            if (startup is KuroeSessionStartup.Rejected rejected)
            {
                output.Hint(rejected.Warnings);
                output.Report(rejected.Errors);

                return ExitCodes.Failure;
            }

            var started = (KuroeSessionStartup.Started)startup;
            IClientSession client = new LocalKuroeClientSession(started.Session, started.Warnings);
            return await RunInterfaceAsync(client).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            output.Report([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);

            return ExitCodes.Failure;
        }
    }

    /// <summary>校验远程服务端地址：只接受 http 或 https 的绝对地址且主机名非空，不合法时为空。</summary>
    private static Uri? RemoteAddress(string remoteUrl) =>
        Uri.TryCreate(remoteUrl, UriKind.Absolute, out Uri? parsed)
        && (string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        && !string.IsNullOrEmpty(parsed.Host)
            ? parsed
            : null;

    private async Task<int> RunRemoteAsync(Uri address)
    {
        IClientSession client = new KuroeNetworkClientSession(new HttpTransport(address));
        return await RunInterfaceAsync(client).ConfigureAwait(false);
    }

    /// <summary>连接客户端会话，报出恢复失败，进入界面，界面结束后收口。</summary>
    private async Task<int> RunInterfaceAsync(IClientSession client)
    {
        await using (client.ConfigureAwait(false))
        {
            ErrorOr<ClientStartup> startup = await client.ConnectAsync().ConfigureAwait(false);
            if (startup.IsError)
            {
                recovery.Report(startup.ErrorsOrEmptyList);

                return ExitCodes.Failure;
            }

            output.Hint(startup.Value.Warnings);
            recovery.Report(startup.Value.RecoveryFailures);
            IReadOnlyList<Error> notices =
            [
                .. startup.Value.Warnings,
                .. startup.Value.RecoveryFailures,
            ];

            using ITuiShell shell = createShell(client, notices);
            shell.Run();
        }

        return ExitCodes.Success;
    }

}
