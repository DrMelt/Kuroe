using System.CommandLine;
using System.CommandLine.Help;

namespace Kuroe.Console;

/// <summary>全屏终端的命令树：根命令即入口，带工作目录与远程地址选项，动作委派给启动器。帮助与解析报错由命令行库给出。</summary>
internal static class TuiCommandLine
{
    /// <summary>构建根命令，动作交给启动器的运行入口。</summary>
    public static RootCommand Build(Func<string?, string?, Task<int>> run)
    {
        RootCommand root = new("Kuroe 全屏交互终端");
        root.Options.OfType<HelpOption>().Single().Description = "显示帮助与用法信息";
        Option<string?> workDirectory = new("--work-directory", "-d")
        {
            Description = "工作目录，与远程地址都未指定时在启动选择页选择",
        };
        Option<string?> remote = new("--remote", "-r")
        {
            Description = "远程服务端地址，与工作目录都未指定时在启动选择页选择",
        };
        root.Options.Add(workDirectory);
        root.Options.Add(remote);
        root.SetAction(parseResult => run(parseResult.GetValue(workDirectory), parseResult.GetValue(remote)));

        return root;
    }
}
