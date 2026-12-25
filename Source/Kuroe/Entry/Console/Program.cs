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
        Path.Combine(AppContext.BaseDirectory, "source")),
    new TuiRecovery(output),
    (session, notices) => new TerminalGuiShell(session, notices));

ParseResult parsed = TuiCommandLine.Build(launcher.RunAsync).Parse(args);
return await parsed.InvokeAsync(new InvocationConfiguration { Output = Console.Error }, CancellationToken.None);
