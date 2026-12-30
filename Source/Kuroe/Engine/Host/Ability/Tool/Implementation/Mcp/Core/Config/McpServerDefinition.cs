using Kuroe.Host.Platform;
using ModelContextProtocol.Client;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;

/// <summary>MCP 服务的连接方式。</summary>
public enum McpTransportKind
{
    /// <summary>以子进程的标准输入输出与本地程序通信。</summary>
    Stdio,

    /// <summary>经 HTTP 与远程服务通信。</summary>
    Http,
}

/// <summary>一个已校验的 MCP 服务连接定义。装配期只读取配置，执行时按本定义建立连接。</summary>
/// <param name="Name">服务名，唯一且构成工具路径的第二段。</param>
/// <param name="Transport">连接方式。</param>
public sealed record McpServerDefinition(string Name, McpTransportKind Transport)
{
    /// <summary>给模型的补充说明。</summary>
    public string? Description { get; init; }

    /// <summary>stdio 连接的启动程序。</summary>
    public string Command { get; init; } = string.Empty;

    /// <summary>stdio 连接的启动参数。</summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>stdio 连接的工作目录模板，可含路径变量；root 未映射时取默认工作目录（任务工作目录），省略模板时取 root 的值。解析结果必须落在工作区内。</summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>stdio 工作目录可用的路径变量名：root 始终可用，另含模板引用的其他变量，按出现顺序去重。</summary>
    public IReadOnlyList<string> WorkingDirectoryVariables =>
    [
        .. new[] { PathVariables.RootName }
            .Concat(PathTemplate.Placeholders(WorkingDirectory ?? string.Empty))
            .Distinct(StringComparer.Ordinal),
    ];

    /// <summary>stdio 连接的附加环境变量，覆盖默认白名单环境。</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>stdio 连接是否继承进程环境变量，默认不继承。</summary>
    public bool InheritEnvironment { get; init; }

    /// <summary>stdio 连接关闭时的等待时间。</summary>
    public TimeSpan ShutdownTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>http 连接的端点地址。</summary>
    public Uri? Endpoint { get; init; }

    /// <summary>http 连接的传输模式。</summary>
    public HttpTransportMode TransportMode { get; init; } = HttpTransportMode.AutoDetect;

    /// <summary>http 连接的附加请求头。</summary>
    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();

    /// <summary>http 连接的连接超时时间。</summary>
    public TimeSpan ConnectionTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>工具调用超时秒数，未给出时不限制。</summary>
    public int? TimeoutSeconds { get; init; }
}
