using System.CommandLine;
using System.CommandLine.Help;

namespace Kuroe.Server;

/// <summary>网络接口的命令树：根命令即入口，只带工作目录与监听地址选项，动作委派给启动器。帮助与解析报错由命令行库给出。</summary>
internal static class ServerCommandLine
{
    /// <summary>默认监听地址，只绑定本地回环。</summary>
    public const string DefaultUrl = "http://127.0.0.1:9680";

    /// <summary>构建根命令，动作交给启动器的运行入口。</summary>
    public static RootCommand Build(Func<string?, string, Task<int>> run, string defaultUrl)
    {
        RootCommand root = new("Kuroe 网络接口：HTTP JSON 接口与 SSE 事件流。");
        root.Options.OfType<HelpOption>().Single().Description = "显示帮助与用法信息";
        Option<string?> workDirectory = new("--work-directory", "-d")
        {
            Description = "工作目录，未指定时用进程当前目录",
        };
        Option<string?> url = new("--url")
        {
            Description = $"监听地址，未指定时取环境变量 KUROE_SERVER_URL，再缺省为 {DefaultUrl}",
            DefaultValueFactory = _ => defaultUrl,
        };
        root.Options.Add(workDirectory);
        root.Options.Add(url);
        root.SetAction(parseResult => run(
            parseResult.GetValue(workDirectory),
            parseResult.GetValue(url) ?? defaultUrl));

        return root;
    }
}
