using System.CommandLine;
using Kuroe.Application.Contract;

using Kuroe.EventGateway.Hosting;
string sourceDirectory = Path.Combine(AppContext.BaseDirectory, "source");
GatewayOutput output = new(Console.Error);
GatewayLauncher launcher = new(
    output,
    KuroeWorkspaces.Resolve,
    Environment.GetEnvironmentVariable,
    (paths, listen, server, readEnvironment, sink) => GatewayHost.RunAsync(
        paths,
        listen,
        server,
        sourceDirectory,
        readEnvironment,
        sink));
string url = GatewayCommandLine.DefaultUrl;
RootCommand root = GatewayCommandLine.Build(launcher.RunAsync, url);
ParseResult parsed = root.Parse(args);

return await parsed.InvokeAsync(
    new InvocationConfiguration { Output = Console.Error },
    CancellationToken.None);
