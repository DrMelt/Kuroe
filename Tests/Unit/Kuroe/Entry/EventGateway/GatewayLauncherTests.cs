using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.TestSupport;
using Xunit;

using Kuroe.EventGateway.Errors;
using Kuroe.EventGateway.Hosting;
namespace Kuroe.EventGateway.Tests;

/// <summary>事件入口启动器：工作目录解析与运行失败映射。</summary>
public sealed class GatewayLauncherTests
{
    private static readonly KuroeWorkspaceLayout Paths = KuroeWorkspaces.At(
        FixedTestRoot.Of("gateway-launcher-tests"));

    [Fact(DisplayName = "工作目录非法时在运行前失败并写出错误")]
    public async Task InvalidWorkDirectoryFailsBeforeServing()
    {
        StringWriter error = new();
        bool served = false;
        GatewayLauncher launcher = new(
            new GatewayOutput(error),
            _ => [Error.Validation(FlowErrorCodes.WorkDirectoryInvalid, "工作目录不是合法路径。")],
            _ => null,
            (_, _, _, _, _) =>
            {
                served = true;

                return Task.FromResult(ExitCodes.Success);
            });

        int code = await launcher.RunAsync("坏\u0000路径", "http://127.0.0.1:1", null);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.False(served);
        Assert.Contains(FlowErrorCodes.WorkDirectoryInvalid, error.ToString(), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "运行入口抛出的异常转为内部错误并返回失败")]
    public async Task ServeFailureBecomesFailureCode()
    {
        StringWriter error = new();
        GatewayLauncher launcher = new(
            new GatewayOutput(error),
            _ => Paths,
            _ => null,
            (_, _, _, _, _) => throw new InvalidOperationException("服务故障"));

        int code = await launcher.RunAsync(null, "http://127.0.0.1:1", null);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains(GatewayErrorCodes.Internal, error.ToString(), StringComparison.Ordinal);
        Assert.Contains("服务故障", error.ToString(), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "运行成功返回服务结果")]
    public async Task SuccessfulRunReturnsServeCode()
    {
        StringWriter error = new();
        string? seenDirectory = null;
        string? seenUrl = null;
        string? seenServer = null;
        GatewayLauncher launcher = new(
            new GatewayOutput(error),
            directory =>
            {
                seenDirectory = directory;

                return Paths;
            },
            _ => null,
            (_, url, server, _, _) =>
            {
                seenUrl = url;
                seenServer = server;

                return Task.FromResult(ExitCodes.Success);
            });

        int code = await launcher.RunAsync("路径", "http://127.0.0.1:6000", "http://127.0.0.1:6001");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal("路径", seenDirectory);
        Assert.Equal("http://127.0.0.1:6000", seenUrl);
        Assert.Equal("http://127.0.0.1:6001", seenServer);
        Assert.Empty(error.ToString());
    }

    [Fact(DisplayName = "未给出远端地址时把空服务端交给运行入口")]
    public async Task NoServerAddressUsesLocalSession()
    {
        StringWriter error = new();
        string? seenServer = "占位";
        GatewayLauncher launcher = new(
            new GatewayOutput(error),
            _ => Paths,
            _ => null,
            (_, _, server, _, _) =>
            {
                seenServer = server;

                return Task.FromResult(ExitCodes.Success);
            });

        int code = await launcher.RunAsync(null, "http://127.0.0.1:6000", null);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Null(seenServer);
    }
}
