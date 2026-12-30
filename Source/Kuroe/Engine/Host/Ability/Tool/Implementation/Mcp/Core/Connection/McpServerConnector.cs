using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using McpImplementation = ModelContextProtocol.Protocol.Implementation;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;

/// <summary>基于 ModelContextProtocol 客户端的 MCP 连接器。每次连接建立独立客户端，会话释放时一并释放客户端与传输。</summary>
/// <param name="time">初始化超时等客户端计时使用的时钟。</param>
/// <param name="loggerFactory">MCP 客户端与传输的日志工厂。</param>
public sealed class McpServerConnector(TimeProvider time, ILoggerFactory loggerFactory) : IMcpServerConnector
{
    private readonly TimeProvider _time = time;
    private readonly ILoggerFactory _loggerFactory = loggerFactory;

    /// <inheritdoc/>
    public async Task<IMcpToolSession> ConnectAsync(
        McpServerDefinition server,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(server);

        IClientTransport transport = CreateTransport(server);
        try
        {
            McpClient client = await McpClient.CreateAsync(
                    transport,
                    new McpClientOptions
                    {
                        ClientInfo = new McpImplementation { Name = "Kuroe", Version = "1.0" },
                        TimeProvider = _time,
                    },
                    _loggerFactory,
                    cancellationToken)
                .ConfigureAwait(false);

            return new McpToolSession(client);
        }
        catch
        {
            if (transport is IAsyncDisposable disposable)
            {
                await disposable.DisposeAsync().ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>按服务定义建立传输。</summary>
    private IClientTransport CreateTransport(McpServerDefinition server) =>
        server.Transport switch
        {
            McpTransportKind.Stdio => new StdioClientTransport(CreateStdioOptions(server), _loggerFactory),
            McpTransportKind.Http => new HttpClientTransport(CreateHttpOptions(server), _loggerFactory),
            _ => throw new InvalidOperationException($"未知的 MCP 连接方式 {server.Transport}。"),
        };

    /// <summary>建立 stdio 传输选项：默认只传安全白名单环境，再合并配置的环境变量；工作目录由调用方解析为工作区内的绝对路径。</summary>
    private static StdioClientTransportOptions CreateStdioOptions(McpServerDefinition server)
    {
        Dictionary<string, string?> environment = [];
        if (!server.InheritEnvironment)
        {
            foreach ((string key, string? value) in StdioClientTransportOptions.GetDefaultEnvironmentVariables())
            {
                if (value is not null)
                {
                    environment[key] = value;
                }
            }
        }

        foreach ((string key, string value) in server.Environment)
        {
            environment[key] = value;
        }

        return new StdioClientTransportOptions
        {
            Name = server.Name,
            Command = server.Command,
            Arguments = [.. server.Arguments],
            WorkingDirectory = server.WorkingDirectory,
            InheritEnvironmentVariables = server.InheritEnvironment,
            EnvironmentVariables = environment,
            ShutdownTimeout = server.ShutdownTimeout,
        };
    }

    /// <summary>建立 http 传输选项。</summary>
    private static HttpClientTransportOptions CreateHttpOptions(McpServerDefinition server) =>
        new()
        {
            Name = server.Name,
            Endpoint = server.Endpoint ?? throw new InvalidOperationException($"MCP 服务 {server.Name} 缺少端点。"),
            TransportMode = server.TransportMode,
            ConnectionTimeout = server.ConnectionTimeout,
            AdditionalHeaders = new Dictionary<string, string>(server.Headers),
        };
}
