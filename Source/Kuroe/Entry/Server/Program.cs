using System.CommandLine;
using Kuroe.Application;
using Kuroe.Application.Contract;
using Kuroe.Server;
using Kuroe.Transport.Http.Server;

string sourceDirectory = Path.Combine(AppContext.BaseDirectory, "source");
ServerOutput output = new(Console.Error);
ServerLauncher launcher = new(
    output,
    KuroeWorkspaces.Resolve,
    paths => KuroeSessionHost.Start(paths, sourceDirectory, ServerLogging.ConfigureSession),
    (session, url, warnings, failures) => ServerEndpoints.RunAsync(session, url, warnings, failures, ServerLogging.ConfigureWeb));
string url = Environment.GetEnvironmentVariable("KUROE_SERVER_URL") ?? ServerCommandLine.DefaultUrl;

RootCommand root = ServerCommandLine.Build(launcher.RunAsync, url);
ParseResult parsed = root.Parse(args);

return await parsed.InvokeAsync(
    new InvocationConfiguration { Output = Console.Error },
    CancellationToken.None);
