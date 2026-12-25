using System.CommandLine;
using Xunit;

namespace Kuroe.Server.Tests;

/// <summary>命令树：根命令带工作目录与监听地址两个选项，帮助与解析报错交给命令行库。</summary>
public sealed class ServerCommandLineTests
{
    [Fact(DisplayName = "无参数时解析成功并使用默认地址")]
    public async Task ParsingWithoutArgumentsUsesTheDefaultUrl()
    {
        string? seenDirectory = null;
        string? seenUrl = null;
        RootCommand root = Build((directory, url) =>
        {
            seenDirectory = directory;
            seenUrl = url;

            return Task.FromResult(ExitCodes.Success);
        });

        Assert.Empty(root.Parse([]).Errors);
        int code = await root.Parse([]).InvokeAsync(
            new InvocationConfiguration { Output = new StringWriter() },
            TestContext.Current.CancellationToken);
        Assert.Equal(ExitCodes.Success, code);
        Assert.Null(seenDirectory);
        Assert.Equal(ServerCommandLine.DefaultUrl, seenUrl);
    }

    [Fact(DisplayName = "工作目录选项接受长选项与短选项")]
    public async Task WorkDirectoryOptionAcceptsBothForms()
    {
        List<string?> seen = [];
        RootCommand root = ServerCommandLine.Build((directory, _) =>
        {
            seen.Add(directory);

            return Task.FromResult(ExitCodes.Success);
        }, ServerCommandLine.DefaultUrl);
        await root.Parse(["--work-directory", "工作"]).InvokeAsync(
            new InvocationConfiguration { Output = new StringWriter() },
            TestContext.Current.CancellationToken);
        await root.Parse(["-d", "另一目录"]).InvokeAsync(
            new InvocationConfiguration { Output = new StringWriter() },
            TestContext.Current.CancellationToken);

        Assert.Equal(["工作", "另一目录"], seen);
    }

    [Fact(DisplayName = "监听地址选项覆盖默认值")]
    public async Task UrlOptionOverridesTheDefault()
    {
        string? seenUrl = null;
        RootCommand root = Build((_, url) =>
        {
            seenUrl = url;

            return Task.FromResult(ExitCodes.Success);
        });

        await root.Parse(["--url", "http://127.0.0.1:6000"]).InvokeAsync(
            new InvocationConfiguration { Output = new StringWriter() },
            TestContext.Current.CancellationToken);

        Assert.Equal("http://127.0.0.1:6000", seenUrl);
    }

    [Fact(DisplayName = "未知选项是解析错误")]
    public void UnknownOptionIsAParseError()
    {
        Assert.NotEmpty(Build((_, _) => Task.FromResult(ExitCodes.Success)).Parse(["--flow", "默认"]).Errors);
    }

    [Fact(DisplayName = "帮助选项打印用法且不运行服务")]
    public async Task HelpOptionPrintsUsageWithoutRunning()
    {
        bool ran = false;
        RootCommand root = Build((_, _) =>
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
    }

    private static RootCommand Build(Func<string?, string, Task<int>> run) =>
        ServerCommandLine.Build(run, ServerCommandLine.DefaultUrl);
}
