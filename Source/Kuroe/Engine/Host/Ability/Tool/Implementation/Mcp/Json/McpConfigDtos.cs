namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json;

/// <summary>MCP 配置文件的形状：字段名与类型在此固定，解释后装配成服务定义。属性必须可写。</summary>
internal sealed class McpConfigDto
{
    /// <summary>顶层 MCP 服务列表。</summary>
    public List<McpServerDto?>? Servers { get; set; }
}

/// <summary>文件里的一个 MCP 服务。</summary>
internal sealed class McpServerDto
{
    /// <summary>服务名，唯一且构成工具路径的第二段。</summary>
    public string? Name { get; set; }

    /// <summary>连接方式：stdio 或 http。省略时按给出的字段推断。</summary>
    public string? Transport { get; set; }

    /// <summary>给模型的补充说明。</summary>
    public string? Description { get; set; }

    /// <summary>stdio 连接的启动程序。</summary>
    public string? Command { get; set; }

    /// <summary>stdio 连接的启动参数。</summary>
    public List<string>? Arguments { get; set; }

    /// <summary>stdio 连接的工作目录模板，可含路径变量；root 未映射时取任务工作目录，省略时取 root 的值，解析结果必须在工作区内。</summary>
    public string? WorkingDirectory { get; set; }

    /// <summary>stdio 连接的附加环境变量。</summary>
    public Dictionary<string, string>? Environment { get; set; }

    /// <summary>stdio 连接是否继承进程环境变量；未给出时不继承。</summary>
    public bool? InheritEnvironment { get; set; }

    /// <summary>stdio 连接关闭时的等待秒数。</summary>
    public int? ShutdownTimeoutSeconds { get; set; }

    /// <summary>http 连接的端点地址，必须是绝对的 http 或 https 地址。</summary>
    public string? Endpoint { get; set; }

    /// <summary>http 连接的传输模式：AutoDetect、StreamableHttp 或 Sse。</summary>
    public string? TransportMode { get; set; }

    /// <summary>http 连接的附加请求头。</summary>
    public Dictionary<string, string>? Headers { get; set; }

    /// <summary>http 连接的连接超时秒数。</summary>
    public int? ConnectionTimeoutSeconds { get; set; }

    /// <summary>工具调用超时秒数。</summary>
    public int? TimeoutSeconds { get; set; }
}
