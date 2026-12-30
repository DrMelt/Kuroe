using ErrorOr;
using Kuroe.Application.Contract;

using Kuroe.EventGateway.Errors;
namespace Kuroe.EventGateway.Hosting;

/// <summary>事件入口的启动器：解析工作目录后把监听地址、远端服务端地址与环境读取交给运行入口，统一映射失败为 stderr 与退出码。</summary>
internal sealed class GatewayLauncher(
    GatewayOutput output,
    Func<string?, ErrorOr<KuroeWorkspaceLayout>> resolveDirectory,
    Func<string, string?> readEnvironment,
    Func<KuroeWorkspaceLayout, string, string?, Func<string, string?>, IGatewayOutput, Task<int>> serve)
{
    /// <summary>解析工作目录、运行事件入口，并在失败时写出错误。</summary>
    public async Task<int> RunAsync(string? workDirectory, string url, string? serverUrl)
    {
        try
        {
            ErrorOr<KuroeWorkspaceLayout> paths = resolveDirectory(workDirectory);
            if (paths.IsError)
            {
                output.Report(paths.ErrorsOrEmptyList);

                return ExitCodes.Failure;
            }

            return await serve(paths.Value, url, serverUrl, readEnvironment, output).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            output.Report([Error.Unexpected(GatewayErrorCodes.Internal, ex.Message)]);

            return ExitCodes.Failure;
        }
    }
}
