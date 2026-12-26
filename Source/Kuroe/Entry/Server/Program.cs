using System.CommandLine;
using Kuroe.Application;
using Kuroe.Application.Contract;
using Kuroe.Server;
using Kuroe.Transport.Http.Server;

string sourceDirectory = Path.Combine(AppContext.BaseDirectory, "source");
TimeProvider logClock = TimeProvider.System;
ServerOutput output = new(Console.Error);
ServerLauncher launcher = new(
    output,
    KuroeWorkspaces.Resolve,
    (paths, logFile) => KuroeSessionHost.Start(
        paths,
        sourceDirectory,
        services => ServerLogging.ConfigureSession(services, logFile, logClock)),
    (session, url, warnings, failures, logFile) => ServerEndpoints.RunAsync(
        session,
        url,
        warnings,
        failures,
        builder => ServerLogging.ConfigureWeb(builder, logFile, logClock)));
string url = Environment.GetEnvironmentVariable("KUROE_SERVER_URL") ?? ServerCommandLine.DefaultUrl;

RootCommand root = ServerCommandLine.Build(launcher.RunAsync, url);
ParseResult parsed = root.Parse(args);

return await parsed.InvokeAsync(
    new InvocationConfiguration { Output = Console.Error },
    CancellationToken.None);
