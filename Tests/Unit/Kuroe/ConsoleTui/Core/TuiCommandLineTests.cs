using System.CommandLine;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>命令树：根命令只有一个业务选项，帮助与解析报错交给命令行库，动作委派给运行入口。</summary>
public sealed class TuiCommandLineTests
{
    [Fact(DisplayName = "无参数时解析成功")]
    public void Parsing_without_arguments_succeeds()
    {
        Assert.Empty(Build().Parse([]).Errors);
    }

    [Fact(DisplayName = "工作目录选项接受长选项与短选项")]
    public void Work_directory_option_accepts_both_forms()
    {
        RootCommand root = Build();

        Assert.Empty(root.Parse(["--work-directory", "工作"]).Errors);
        Assert.Equal("工作", root.Parse(["-d", "工作"]).GetValue(root.Options.OfType<Option<string?>>().Single()));
    }

    [Fact(DisplayName = "未知选项是解析错误")]
    public void Unknown_option_is_a_parse_error()
    {
        Assert.NotEmpty(Build().Parse(["--flow", "默认"]).Errors);
    }

    [Fact(DisplayName = "解析出的工作目录交给运行入口")]
    public async Task Parsed_work_directory_reaches_the_run_entry()
    {
        string? seen = null;
        RootCommand root = TuiCommandLine.Build(directory =>
        {
            seen = directory;

            return Task.FromResult(ExitCodes.Success);
        });

        int code = await root.Parse(["-d", "工作"]).InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal("工作", seen);
    }

    [Fact(DisplayName = "运行入口的退出码原样作为命令结果")]
    public async Task Run_exit_code_becomes_the_command_result()
    {
        RootCommand root = TuiCommandLine.Build(_ => Task.FromResult(ExitCodes.Failure));

        int code = await root.Parse([]).InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ExitCodes.Failure, code);
    }

    private static RootCommand Build() => TuiCommandLine.Build(_ => Task.FromResult(ExitCodes.Success));
}