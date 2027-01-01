using System.CommandLine;
using System.CommandLine.Help;

namespace Kuroe.EventGateway.Hosting;

/// <summary>事件入口的命令树：根命令只带工作目录、监听地址与服务端地址，动作委派给启动器。</summary>
internal static class GatewayCommandLine
{
    /// <summary>默认监听地址，只绑定本地回环。</summary>
    public const string DefaultUrl = "http://127.0.0.1:9681";

    /// <summary>构建根命令，动作交给启动器的运行入口。</summary>
    public static RootCommand Build(
        Func<string?, string, string?, Task<int>> run,
        string defaultUrl)
    {
        RootCommand root = new("Kuroe 事件入口：接收 GitHub、GitLab、Forgejo 与 Gitea 事件并触发任务。");
        root.Options.OfType<HelpOption>().Single().Description = "显示帮助与用法信息";
        Option<string?> workDirectory = new("--work-directory", "-d")
        {
            Description = "工作目录，未指定时用进程当前目录",
        };
        Option<string?> url = new("--url")
        {
            Description = $"监听地址，未指定时取默认值 {DefaultUrl}",
            DefaultValueFactory = _ => defaultUrl,
        };
        Option<string?> serverUrl = new("--server")
        {
            Description = "远端服务端地址，未指定时使用进程内本地会话",
        };
        root.Options.Add(workDirectory);
        root.Options.Add(url);
        root.Options.Add(serverUrl);
        root.SetAction(parseResult => run(
            parseResult.GetValue(workDirectory),
            parseResult.GetValue(url) ?? defaultUrl,
            parseResult.GetValue(serverUrl)));

        return root;
    }
}
