using System.CommandLine;
using Kuroe.Application;
using Kuroe.Application.Contract;
using Kuroe.Console;
using Kuroe.Transport.Http.Client;

TuiOutput output = new(Console.Error);
TuiLauncher launcher = new(
    output,
    () => InteractiveTerminal.IsAvailable(Console.IsInputRedirected, Console.IsOutputRedirected),
    KuroeWorkspaces.Resolve,
    paths => KuroeSessionHost.Start(
        paths,
        Path.Combine(AppContext.BaseDirectory, "source")),
    new TuiRecovery(output),
    (session, notices, sessions) => new TerminalGuiShell(session, notices, sessions),
    address => new KuroeNetworkClientSession(new HttpTransport(address)),
    TuiStartupSelector.Choose);

ParseResult parsed = TuiCommandLine.Build(launcher.RunAsync).Parse(args);
return await parsed.InvokeAsync(new InvocationConfiguration { Output = Console.Error }, CancellationToken.None);
