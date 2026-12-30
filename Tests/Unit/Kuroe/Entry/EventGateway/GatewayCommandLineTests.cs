using System.CommandLine;
using Xunit;

using Kuroe.EventGateway.Hosting;
namespace Kuroe.EventGateway.Tests;

/// <summary>事件入口命令树：默认值、选项解析与帮助。</summary>
public sealed class GatewayCommandLineTests
{
    [Fact(DisplayName = "无参数时解析成功并使用默认监听地址且不指定远端服务端")]
    public async Task ParsingWithoutArgumentsUsesDefaults()
    {
        string? seenUrl = null;
        string? seenServer = "占位";
        RootCommand root = Build((_, url, server) =>
        {
            seenUrl = url;
            seenServer = server;

            return Task.FromResult(ExitCodes.Success);
        });

        int code = await root.Parse([]).InvokeAsync(
            new InvocationConfiguration { Output = new StringWriter() },
            TestContext.Current.CancellationToken);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(GatewayCommandLine.DefaultUrl, seenUrl);
        Assert.Null(seenServer);
    }

    [Fact(DisplayName = "未知选项是解析错误")]
    public void UnknownOptionIsAParseError() =>
        Assert.NotEmpty(Build((_, _, _) => Task.FromResult(ExitCodes.Success)).Parse(["--flow", "默认"]).Errors);

    [Fact(DisplayName = "帮助选项打印用法且不运行服务")]
    public async Task HelpOptionPrintsUsageWithoutRunning()
    {
        bool ran = false;
        RootCommand root = Build((_, _, _) =>
        {
            ran = true;

            return Task.FromResult(ExitCodes.Success);
        });
        StringWriter output = new();
        ParseResult parsed = root.Parse(["-h"]);

        Assert.Empty(parsed.Errors);
        int code = await parsed.InvokeAsync(
            new InvocationConfiguration { Output = output },
            TestContext.Current.CancellationToken);

        Assert.Equal(ExitCodes.Success, code);
        Assert.False(ran);
        Assert.Contains("工作目录", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("监听地址", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("远端服务端地址", output.ToString(), StringComparison.Ordinal);
    }

    private static RootCommand Build(Func<string?, string, string?, Task<int>> run) =>
        GatewayCommandLine.Build(run, GatewayCommandLine.DefaultUrl);
}
