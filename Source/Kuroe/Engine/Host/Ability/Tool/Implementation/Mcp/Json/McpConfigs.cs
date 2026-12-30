using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Implementation.Mcp.Config;
using Kuroe.Host.Platform;
using ModelContextProtocol.Client;

namespace Kuroe.Host.Ability.Tool.Implementation.Mcp.Json;

/// <summary>MCP 配置文本的解析与校验。只解析配置文本，不读取文件，也不连接服务端。</summary>
public static class McpConfigs
{
    private const int MaxTimeoutSeconds = int.MaxValue / 1000;

    /// <summary>解析并校验 MCP 配置文本。</summary>
    /// <param name="text">配置文本。</param>
    /// <param name="workingDirectory">工作区根目录，用于校验不含变量的绝对工作目录是否位于工作区内。</param>
    /// <param name="source">配置来源，用于错误说明。</param>
    public static ErrorOr<IReadOnlyList<McpServerDefinition>> Parse(
        string text,
        string workingDirectory,
        string source)
    {
        McpConfigDto? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(text, McpConfigJson.Default.McpConfigDto);
        }
        catch (JsonException ex)
        {
            return [McpConfigErrors.Format($"{source}：{ex.Message}")];
        }

        if (parsed is null)
        {
            return [McpConfigErrors.Format($"{source} 的内容是 null。")];
        }

        List<Error> errors = [];
        List<McpServerDefinition> servers = [];
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);

        foreach (McpServerDto? dto in parsed.Servers ?? [])
        {
            if (dto is null)
            {
                errors.Add(McpConfigErrors.Invalid("(未命名)", "服务条目是 null。"));
                continue;
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                errors.Add(McpConfigErrors.Invalid("(未命名)", "服务名不能为空。"));
            }
            else
            {
                if (!IsSegment(dto.Name))
                {
                    errors.Add(McpConfigErrors.Invalid(dto.Name, $"服务名 {dto.Name} 只能写字母、数字、下划线与连字符。"));
                }

                if (!names.Add(dto.Name))
                {
                    errors.Add(McpConfigErrors.Invalid(dto.Name, "服务名重复，服务名不区分大小写唯一。"));
                }
            }

            string name = string.IsNullOrWhiteSpace(dto.Name) ? "(未命名)" : dto.Name;
            ErrorOr<McpServerDefinition> converted = ToDefinition(dto, name, workingDirectory);
            if (converted.IsError)
            {
                errors.AddRange(converted.ErrorsOrEmptyList);
                continue;
            }

            servers.Add(converted.Value);
        }

        return errors.Count > 0 ? errors : servers;
    }

    /// <summary>把一条服务配置转换成已校验的定义，全部非法项一次给出。</summary>
    private static ErrorOr<McpServerDefinition> ToDefinition(
        McpServerDto dto,
        string name,
        string workingDirectory)
    {
        List<Error> errors = [];
        if (!TryParseTransport(dto.Transport, name, errors, out McpTransportKind? transport))
        {
            return errors;
        }

        McpServerDefinition? definition = transport == McpTransportKind.Stdio
            ? BuildStdio(dto, name, workingDirectory, errors)
            : BuildHttp(dto, name, errors);

        if (dto.TimeoutSeconds is { } timeout && (timeout < 1 || timeout > MaxTimeoutSeconds))
        {
            errors.Add(McpConfigErrors.Invalid(name, $"TimeoutSeconds 必须是 1 到 {MaxTimeoutSeconds} 之间的整数。"));
        }

        if (errors.Count > 0 || definition is null)
        {
            return errors.Count > 0 ? errors : [McpConfigErrors.Invalid(name, "服务定义不完整。")];
        }

        return definition with { TimeoutSeconds = dto.TimeoutSeconds };
    }

    /// <summary>解释连接方式，只接受 stdio 与 http。</summary>
    private static bool TryParseTransport(
        string? text,
        string name,
        List<Error> errors,
        out McpTransportKind? transport)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            errors.Add(McpConfigErrors.Invalid(name, "Transport 必须设置，只能是 stdio 或 http。"));
            transport = null;

            return false;
        }

        if (string.Equals(text, "stdio", StringComparison.OrdinalIgnoreCase))
        {
            transport = McpTransportKind.Stdio;

            return true;
        }

        if (string.Equals(text, "http", StringComparison.OrdinalIgnoreCase))
        {
            transport = McpTransportKind.Http;

            return true;
        }

        errors.Add(McpConfigErrors.Invalid(name, $"Transport 只能是 stdio 或 http，当前为 {text}。"));
        transport = null;

        return false;
    }

    /// <summary>校验并建立 stdio 连接的配置。</summary>
    private static McpServerDefinition? BuildStdio(
        McpServerDto dto,
        string name,
        string workingDirectory,
        List<Error> errors)
    {
        int before = errors.Count;
        if (string.IsNullOrWhiteSpace(dto.Command))
        {
            errors.Add(McpConfigErrors.Invalid(name, "stdio 服务的 Command 不能为空。"));
        }

        if (dto.Arguments is { } arguments && arguments.Any(argument => argument is null))
        {
            errors.Add(McpConfigErrors.Invalid(name, "Arguments 不能含 null。"));
        }

        string? workingPath = string.IsNullOrWhiteSpace(dto.WorkingDirectory) ? null : dto.WorkingDirectory;
        if (workingPath is not null)
        {
            IReadOnlyList<string> placeholders = PathTemplate.Placeholders(workingPath);
            foreach (string placeholder in placeholders)
            {
                if (PathTemplate.InvalidNameReason(placeholder, "路径") is { } reason)
                {
                    errors.Add(McpConfigErrors.Invalid(name, $"WorkingDirectory 的占位符不合法：{reason}"));
                }
            }

            if (placeholders.Count == 0
                && Path.IsPathFullyQualified(workingPath)
                && !WorkspacePath.TryResolve(workingDirectory, workingPath, out _))
            {
                errors.Add(McpConfigErrors.Invalid(name, $"WorkingDirectory {workingPath} 不是工作区内的合法路径。"));
            }
        }

        ValidateMap(dto.Environment, "Environment", name, errors);

        int shutdownSeconds = 5;
        if (dto.ShutdownTimeoutSeconds is { } shutdown)
        {
            if (shutdown < 1 || shutdown > MaxTimeoutSeconds)
            {
                errors.Add(McpConfigErrors.Invalid(
                    name,
                    $"ShutdownTimeoutSeconds 必须是 1 到 {MaxTimeoutSeconds} 之间的整数。"));
            }
            else
            {
                shutdownSeconds = shutdown;
            }
        }

        RejectHttpFields(dto, name, errors);

        if (errors.Count > before)
        {
            return null;
        }

        return new McpServerDefinition(name, McpTransportKind.Stdio)
        {
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description,
            Command = dto.Command ?? string.Empty,
            Arguments = dto.Arguments is null ? [] : [.. dto.Arguments],
            WorkingDirectory = workingPath,
            Environment = CopyMap(dto.Environment),
            InheritEnvironment = dto.InheritEnvironment ?? false,
            ShutdownTimeout = TimeSpan.FromSeconds(shutdownSeconds),
        };
    }

    /// <summary>校验并建立 http 连接的配置。</summary>
    private static McpServerDefinition? BuildHttp(
        McpServerDto dto,
        string name,
        List<Error> errors)
    {
        int before = errors.Count;
        Uri? endpoint = null;
        if (string.IsNullOrWhiteSpace(dto.Endpoint))
        {
            errors.Add(McpConfigErrors.Invalid(name, "http 服务的 Endpoint 不能为空。"));
        }
        else if (!Uri.TryCreate(dto.Endpoint, UriKind.Absolute, out endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            errors.Add(McpConfigErrors.Invalid(name, $"Endpoint {dto.Endpoint} 必须是绝对的 http 或 https 地址。"));
        }

        HttpTransportMode mode = HttpTransportMode.AutoDetect;
        if (!string.IsNullOrWhiteSpace(dto.TransportMode))
        {
            if (Enum.TryParse(dto.TransportMode, ignoreCase: true, out HttpTransportMode parsed))
            {
                mode = parsed;
            }
            else
            {
                errors.Add(McpConfigErrors.Invalid(
                    name,
                    $"TransportMode 只能是 AutoDetect、StreamableHttp 或 Sse，当前为 {dto.TransportMode}。"));
            }
        }

        ValidateMap(dto.Headers, "Headers", name, errors);

        int connectionSeconds = 30;
        if (dto.ConnectionTimeoutSeconds is { } connection)
        {
            if (connection < 1 || connection > MaxTimeoutSeconds)
            {
                errors.Add(McpConfigErrors.Invalid(
                    name,
                    $"ConnectionTimeoutSeconds 必须是 1 到 {MaxTimeoutSeconds} 之间的整数。"));
            }
            else
            {
                connectionSeconds = connection;
            }
        }

        RejectStdioFields(dto, name, errors);

        if (errors.Count > before)
        {
            return null;
        }

        return new McpServerDefinition(name, McpTransportKind.Http)
        {
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description,
            Endpoint = endpoint,
            TransportMode = mode,
            Headers = CopyMap(dto.Headers),
            ConnectionTimeout = TimeSpan.FromSeconds(connectionSeconds),
        };
    }

    /// <summary>校验配置的键值表：键不能空白。返回是否合规。</summary>
    private static bool ValidateMap(
        Dictionary<string, string>? map,
        string field,
        string name,
        List<Error> errors)
    {
        if (map is null)
        {
            return true;
        }

        bool valid = true;
        foreach ((string key, string? value) in map)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                errors.Add(McpConfigErrors.Invalid(name, $"{field} 的键不能为空。"));
                valid = false;
            }
            else if (value is null)
            {
                errors.Add(McpConfigErrors.Invalid(name, $"{field} 的 {key} 不能是 null。"));
                valid = false;
            }
        }

        return valid;
    }

    /// <summary>stdio 服务不能设置 http 专用字段。</summary>
    private static void RejectHttpFields(McpServerDto dto, string name, List<Error> errors)
    {
        if (!string.IsNullOrWhiteSpace(dto.Endpoint))
        {
            errors.Add(McpConfigErrors.Invalid(name, "stdio 服务不能设置 Endpoint。"));
        }

        if (!string.IsNullOrWhiteSpace(dto.TransportMode))
        {
            errors.Add(McpConfigErrors.Invalid(name, "stdio 服务不能设置 TransportMode。"));
        }

        if (dto.Headers is not null)
        {
            errors.Add(McpConfigErrors.Invalid(name, "stdio 服务不能设置 Headers。"));
        }

        if (dto.ConnectionTimeoutSeconds is not null)
        {
            errors.Add(McpConfigErrors.Invalid(name, "stdio 服务不能设置 ConnectionTimeoutSeconds。"));
        }
    }

    /// <summary>http 服务不能设置 stdio 专用字段。</summary>
    private static void RejectStdioFields(McpServerDto dto, string name, List<Error> errors)
    {
        if (!string.IsNullOrWhiteSpace(dto.Command))
        {
            errors.Add(McpConfigErrors.Invalid(name, "http 服务不能设置 Command。"));
        }

        if (dto.Arguments is not null)
        {
            errors.Add(McpConfigErrors.Invalid(name, "http 服务不能设置 Arguments。"));
        }

        if (!string.IsNullOrWhiteSpace(dto.WorkingDirectory))
        {
            errors.Add(McpConfigErrors.Invalid(name, "http 服务不能设置 WorkingDirectory。"));
        }

        if (dto.Environment is not null)
        {
            errors.Add(McpConfigErrors.Invalid(name, "http 服务不能设置 Environment。"));
        }

        if (dto.InheritEnvironment is not null)
        {
            errors.Add(McpConfigErrors.Invalid(name, "http 服务不能设置 InheritEnvironment。"));
        }

        if (dto.ShutdownTimeoutSeconds is not null)
        {
            errors.Add(McpConfigErrors.Invalid(name, "http 服务不能设置 ShutdownTimeoutSeconds。"));
        }
    }

    private static Dictionary<string, string> CopyMap(Dictionary<string, string>? map) =>
        map is null ? [] : new Dictionary<string, string>(map);

    /// <summary>服务名与工具名是否符合同一路径段规则：字母、数字、下划线与连字符。</summary>
    private static bool IsSegment(string value) =>
        value.Length > 0 && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');
}
