using System.CommandLine;
using Kuroe.Application;
using Kuroe.Application.Contract;
using Kuroe.Console;

TuiOutput output = new(Console.Error);
TuiLauncher launcher = new(
    output,
    () => InteractiveTerminal.IsAvailable(Console.IsInputRedirected, Console.IsOutputRedirected),
    KuroeWorkspaces.Resolve,
    paths => KuroeSessionHost.Start(
        paths,
        Path.Combine(AppContext.BaseDirectory, "source"),
        new ApplicationAssemblyOptions()),
    new TuiRecovery(output),
    (session, notices) => new TerminalGuiShell(session, notices));

// 全屏界面独占终端：解析输出、帮助与错误都写 stderr，不写标准输出
ParseResult parsed = TuiCommandLine.Build(launcher.RunAsync).Parse(args);
return await parsed.InvokeAsync(new InvocationConfiguration { Output = Console.Error }, CancellationToken.None);
