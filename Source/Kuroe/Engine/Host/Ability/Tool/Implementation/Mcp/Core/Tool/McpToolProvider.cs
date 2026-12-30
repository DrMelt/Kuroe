using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Connection;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Tool;

/// <summary>按本执行声明的工具白名单动态发现 MCP 工具：每次准备重新连接相关服务并列出工具，不跨执行缓存，执行结束时释放连接。</summary>
/// <param name="servers">已校验的 MCP 服务定义。</param>
/// <param name="connector">建立 MCP 连接的入口。</param>
/// <param name="time">工具调用超时计时使用的时钟。</param>
public sealed class McpToolProvider(
    IReadOnlyList<McpServerDefinition> servers,
    IMcpServerConnector connector,
    TimeProvider time)
{
    private readonly IReadOnlyList<McpServerDefinition> _servers = servers;
    private readonly IMcpServerConnector _connector = connector;
    private readonly TimeProvider _time = time;

    /// <summary>按本轮工具路径白名单连接相关 MCP 服务并发现工具，返回本轮放行的动态工具定义、函数与连接。</summary>
    /// <param name="paths">本轮工具路径白名单，包含附加路径。</param>
    /// <param name="registeredDefinitions">已注册的静态工具定义，用于路径与模型调用名查重。</param>
    /// <param name="working">解析 stdio 服务工作目录的上下文。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    public async Task<ErrorOr<McpToolPreparation>> PrepareAsync(
        IReadOnlyList<ToolPath> paths,
        IReadOnlyList<ToolDefinition> registeredDefinitions,
        McpWorkingContext working,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(registeredDefinitions);
        ArgumentNullException.ThrowIfNull(working);

        List<McpServerDefinition> selected =
        [
            .. _servers.Where(server => IsRequested(server, paths)),
        ];
        if (selected.Count == 0)
        {
            return McpToolPreparation.Empty;
        }

        HashSet<string> usedPaths = new(StringComparer.Ordinal);
        Dictionary<string, List<string>> callNames = new(StringComparer.Ordinal);
        foreach (ToolDefinition definition in registeredDefinitions)
        {
            _ = usedPaths.Add(definition.Path.Value);
            AddCallName(callNames, definition.Path);
        }

        List<ToolDefinition> definitions = [];
        List<ToolFunction> functions = [];
        List<IAsyncDisposable> sessions = [];
        List<Error> errors = [];

        foreach (McpServerDefinition configured in selected)
        {
            ErrorOr<McpServerDefinition> resolved = ResolveWorkingDirectory(configured, working);
            if (resolved.IsError)
            {
                await DisposeAllAsync(sessions).ConfigureAwait(false);
                return resolved.ErrorsOrEmptyList;
            }

            McpServerDefinition server = resolved.Value;
            IMcpToolSession session;
            try
            {
                session = await _connector.ConnectAsync(server, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await DisposeAllAsync(sessions).ConfigureAwait(false);
                throw;
            }
            catch (Exception ex)
            {
                await DisposeAllAsync(sessions).ConfigureAwait(false);
                return [McpRuntimeErrors.Connect(server.Name, $"连接失败：{ex.Message}")];
            }

            sessions.Add(session);

            IReadOnlyList<McpToolDescriptor> tools;
            try
            {
                tools = await session.ListToolsAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await DisposeAllAsync(sessions).ConfigureAwait(false);
                throw;
            }
            catch (Exception ex)
            {
                await DisposeAllAsync(sessions).ConfigureAwait(false);
                return [McpRuntimeErrors.Connect(server.Name, $"工具发现失败：{ex.Message}")];
            }

            foreach (McpToolDescriptor tool in tools)
            {
                AddServerTool(server, session, tool, paths, usedPaths, callNames, definitions, functions, errors);
            }

            if (errors.Count > 0)
            {
                await DisposeAllAsync(sessions).ConfigureAwait(false);
                return errors;
            }
        }

        return new McpToolPreparation(definitions, functions, sessions);
    }

    /// <summary>解析 stdio 服务工作目录：按最长路径前缀取变量映射，root 缺失时取默认工作目录，模板展开后必须落在工作区内。</summary>
    private static ErrorOr<McpServerDefinition> ResolveWorkingDirectory(
        McpServerDefinition server,
        McpWorkingContext working)
    {
        if (server.Transport != McpTransportKind.Stdio)
        {
            return server;
        }

        IReadOnlyDictionary<string, string?>? mapping = LongestMapping(working.VariableValues, $"mcp/{server.Name}");
        string? VariableText(string name) =>
            mapping is not null && mapping.TryGetValue(name, out string? value)
                ? value
                : name == PathVariables.RootName ? working.DefaultWorkingDirectory : null;

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            working.WorkspaceRoot,
            VariableText,
            server.WorkingDirectory,
            server.WorkingDirectoryVariables);
        if (resolved.IsError)
        {
            return McpRuntimeErrors.WorkingDirectory(server.Name, resolved.FirstError.Description);
        }

        return server with { WorkingDirectory = resolved.Value.Path.Value };
    }

    /// <summary>取允许服务路径的最长映射前缀。</summary>
    private static IReadOnlyDictionary<string, string?>? LongestMapping(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string?>> values,
        string serverPath) =>
        values
            .Select(pair => (Prefix: new ToolPath(pair.Key), Values: pair.Value))
            .Where(candidate => candidate.Prefix.Allows(serverPath))
            .OrderByDescending(candidate => candidate.Prefix.Value.Length)
            .Select(candidate => candidate.Values)
            .FirstOrDefault();

    /// <summary>把服务列出的一个工具转换成定义与函数，只保留本轮白名单放行的工具，并校验名字与冲突。</summary>
    private void AddServerTool(
        McpServerDefinition server,
        IMcpToolSession session,
        McpToolDescriptor tool,
        IReadOnlyList<ToolPath> paths,
        HashSet<string> usedPaths,
        Dictionary<string, List<string>> callNames,
        List<ToolDefinition> definitions,
        List<ToolFunction> functions,
        List<Error> errors)
    {
        if (string.IsNullOrWhiteSpace(tool.Name) || !IsSegment(tool.Name))
        {
            errors.Add(McpRuntimeErrors.Connect(
                server.Name,
                $"服务返回的工具名 {tool.Name} 只能写字母、数字、下划线与连字符。"));
            return;
        }

        ToolPath path = new($"mcp/{server.Name}/{tool.Name}");
        if (!paths.Any(entry => entry.Allows(path.Value)))
        {
            return;
        }

        if (!usedPaths.Add(path.Value))
        {
            errors.Add(McpRuntimeErrors.Duplicate(path.Value));
            return;
        }

        string callName = path.CallName.Value;
        if (callNames.TryGetValue(callName, out List<string>? existing)
            && existing.Any(value => !string.Equals(value, path.Value, StringComparison.Ordinal)))
        {
            existing.Add(path.Value);
            errors.Add(McpRuntimeErrors.CallNameConflict(callName, [.. existing]));
            return;
        }

        AddCallName(callNames, path);
        ToolDefinition definition = CreateDefinition(server, tool, path);
        definitions.Add(definition);
        functions.Add(CreateFunction(server, session, tool.Name, definition));
    }

    /// <summary>按服务描述的工具建立宿主工具定义。</summary>
    private static ToolDefinition CreateDefinition(
        McpServerDefinition server,
        McpToolDescriptor tool,
        ToolPath path)
    {
        string description = string.IsNullOrWhiteSpace(tool.Description)
            ? $"MCP 服务 {server.Name} 的工具 {tool.Name}"
            : tool.Description;
        ToolInputSchema input = tool.InputSchema.ValueKind == JsonValueKind.Object
            ? ToolInputSchema.FromJson(tool.InputSchema)
            : ToolInputSchema.Empty;

        return ToolDefinition.WithData(
            path,
            description,
            input,
            McpToolJson.Default.McpToolData);
    }

    /// <summary>建立调用服务端工具的异步函数。</summary>
    private ToolFunction CreateFunction(
        McpServerDefinition server,
        IMcpToolSession session,
        string rawName,
        ToolDefinition definition) =>
        ToolFunction.BindAsync(
            definition,
            (arguments, cancellationToken) => CallAsync(server, session, rawName, arguments, cancellationToken));

    /// <summary>调用服务端工具并转换为统一工具负载或错误。</summary>
    private async ValueTask<ErrorOr<ToolPayload>> CallAsync(
        McpServerDefinition server,
        IMcpToolSession session,
        string rawName,
        ToolCallArguments arguments,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource? timeout = server.TimeoutSeconds is { } seconds
            ? new CancellationTokenSource(TimeSpan.FromSeconds(seconds), _time)
            : null;
        using CancellationTokenSource? linked = timeout is null
            ? null
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        CancellationToken callToken = linked?.Token ?? cancellationToken;

        try
        {
            McpCallResult result = await session
                .CallToolAsync(rawName, arguments.Values, callToken)
                .ConfigureAwait(false);
            if (result.IsError)
            {
                string message = DescribeError(result.Content);
                return ToolErrors.Execute(message.Length > 0
                    ? message
                    : $"MCP 工具 {server.Name}/{rawName} 返回错误。");
            }

            return ToolDataJson.Payload(
                new McpToolData(result.Content, result.StructuredContent),
                McpToolJson.Default.McpToolData);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (timeout?.IsCancellationRequested == true)
        {
            return ToolErrors.Execute($"MCP 工具 {server.Name}/{rawName} 调用超时（{server.TimeoutSeconds} 秒）。");
        }
        catch (Exception ex)
        {
            return ToolErrors.Execute($"MCP 工具 {server.Name}/{rawName} 调用失败：{ex.Message}");
        }
    }

    /// <summary>从服务端错误结果的内容块中取出文字说明。</summary>
    private static string DescribeError(IReadOnlyList<JsonElement> content)
    {
        List<string> texts = [];
        foreach (JsonElement block in content)
        {
            if (block.ValueKind != JsonValueKind.Object
                || !block.TryGetProperty("type", out JsonElement type)
                || type.ValueKind != JsonValueKind.String
                || type.GetString() != "text"
                || !block.TryGetProperty("text", out JsonElement text)
                || text.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            if (text.GetString() is { Length: > 0 } value)
            {
                texts.Add(value);
            }
        }

        return string.Join('\n', texts);
    }

    /// <summary>该服务是否被本轮工具白名单涉及：白名单是服务路径的祖先、自身或子树。</summary>
    private static bool IsRequested(McpServerDefinition server, IReadOnlyList<ToolPath> paths)
    {
        string serverPath = $"mcp/{server.Name}";
        ToolPath serverToolPath = new(serverPath);

        return paths.Any(entry =>
            entry.Allows(serverPath)
            || serverToolPath.Allows(entry.Value));
    }

    /// <summary>把一条路径记入模型调用名表。</summary>
    private static void AddCallName(Dictionary<string, List<string>> callNames, ToolPath path)
    {
        string callName = path.CallName.Value;
        if (!callNames.TryGetValue(callName, out List<string>? paths))
        {
            callNames[callName] = [path.Value];
        }
        else if (!paths.Contains(path.Value, StringComparer.Ordinal))
        {
            paths.Add(path.Value);
        }
    }

    /// <summary>释放已建立的连接，忽略释放上的异常。</summary>
    private static async Task DisposeAllAsync(IReadOnlyList<IAsyncDisposable> sessions)
    {
        foreach (IAsyncDisposable session in sessions.Reverse())
        {
            try
            {
                await session.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // 准备失败时尽力释放其余连接。
            }
        }
    }

    /// <summary>路径段是否只含字母、数字、下划线与连字符。</summary>
    private static bool IsSegment(string value) =>
        value.Length > 0 && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');
}
