using System.CommandLine;
using Kuroe.Console;
using Kuroe.Host.Composition.Configuration.Files;

TuiOutput output = new(System.Console.Error);
TuiLauncher launcher = new(
    output,
    () => InteractiveTerminal.IsAvailable(System.Console.IsInputRedirected, System.Console.IsOutputRedirected),
    KuroePaths.Resolve,
    paths => TuiSession.Assemble(
        paths,
        Path.Combine(AppContext.BaseDirectory, "source"),
        new TuiAssemblyOptions()),
    new TuiRecovery(output),
    (session, notices) => new TerminalGuiShell(session, notices));

// 全屏界面独占终端：解析输出、帮助与错误都写 stderr，不写标准输出
ParseResult parsed = TuiCommandLine.Build(launcher.RunAsync).Parse(args);
return await parsed.InvokeAsync(new InvocationConfiguration { Output = System.Console.Error }, CancellationToken.None);
