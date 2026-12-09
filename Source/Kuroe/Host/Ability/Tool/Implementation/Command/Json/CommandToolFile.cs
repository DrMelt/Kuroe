using System.Text;
using System.Text.Json;
using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Implementation.Command.Shared;
using Kuroe.Host.Ability.Tool.Json;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Json;

/// <summary>命令工具文件的读入与装配。文件不存在时为空；条目不合法时一次给出全部错误。</summary>
public sealed class CommandToolFile(IWorkspaceFiles files) : IToolFile
{
    private readonly IWorkspaceFiles _files = files;

    /// <summary>本文件层的文件名，位于配置目录下。</summary>
    public string FileName => "tools.json";

    /// <summary>读取命令工具文件，文件不存在时得到空列表。</summary>
    public ErrorOr<IReadOnlyList<ConfiguredTool>> Load(string configDirectory, string workDirectory)
    {
        string file = Path.Combine(configDirectory, FileName);
        if (!_files.FileExists(file))
        {
            return new List<ConfiguredTool>();
        }

        string text;
        try
        {
            using StreamReader reader = new(_files.OpenRead(file), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            text = reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [ToolFileErrors.Read(file, ex.Message)];
        }

        CommandToolFileDto? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(text, CommandToolJson.Default.CommandToolFileDto);
        }
        catch (JsonException ex)
        {
            return [ToolFileErrors.Format($"{file}：{ex.Message}")];
        }

        if (parsed is null)
        {
            return [ToolFileErrors.Format($"{file} 的内容是 null。")];
        }

        ErrorOr<IReadOnlyList<CommandToolDefinition>> definitions = ToDefinitions(parsed, workDirectory);
        if (definitions.IsError)
        {
            return definitions.ErrorsOrEmptyList;
        }

        List<ConfiguredTool> configured = [.. definitions.Value.Select(ToConfigured)];

        return configured;
    }

    /// <summary>配置形态文本：模板项按序拼接，有条件项在文字后给出条件摘要。</summary>
    private static string Configuration(CommandToolDefinition definition) =>
        string.Join(" ", definition.Template.Select(item =>
            item.When is { } when ? $"{item.Text} [{Summary(when)}]" : item.Text));

    /// <summary>条件摘要：原子给出参数与判断，组合给出名称与子摘要。</summary>
    private static string Summary(ICommandToolCondition condition) => condition switch
    {
        CommandToolPresenceCondition presence => $"{presence.Parameter.Value}={presence.Presence}",
        CommandToolFlagCondition flag => $"{flag.Parameter.Value}={(flag.Value ? "True" : "False")}",
        CommandToolAllCondition all => $"All({string.Join(",", all.Conditions.Select(Summary))})",
        CommandToolAnyCondition any => $"Any({string.Join(",", any.Conditions.Select(Summary))})",
        CommandToolNotCondition not => $"Not({Summary(not.Condition)})",
        _ => throw new InvalidOperationException("未知的条件形态。"),
    };

    /// <summary>把定义装配成配置工具记录：定义、配置形态与按执行创建载体的函数。</summary>
    private static ConfiguredTool ToConfigured(CommandToolDefinition definition) =>
        new(
            definition.Definition,
            Configuration(definition),
            binding => new CommandTool(definition, binding));

    /// <summary>装配定义并校验，全部非法项一次给出。</summary>
    private static ErrorOr<IReadOnlyList<CommandToolDefinition>> ToDefinitions(CommandToolFileDto file, string workDirectory)
    {
        List<Error> errors = [];
        List<CommandToolDefinition> definitions = [];
        HashSet<string> paths = [];

        foreach (CommandToolDto dto in file.Tools ?? [])
        {
            if (dto is null)
            {
                errors.Add(CommandToolErrors.Invalid("(未命名)", "工具条目是 null。"));
                continue;
            }

            ErrorOr<CommandToolDefinition> converted = ToDefinition(dto, workDirectory);
            if (converted.IsError)
            {
                errors.AddRange(converted.ErrorsOrEmptyList);
                continue;
            }

            CommandToolDefinition definition = converted.Value;
            if (!paths.Add(definition.Definition.Path.Value))
            {
                errors.Add(CommandToolErrors.Invalid(definition.Definition.Path.Value, "路径重复。"));
                continue;
            }

            errors.AddRange(CommandToolValidation.TemplateReasons(definition)
                .Select(reason => CommandToolErrors.Invalid(definition.Definition.Path.Value, reason)));
            definitions.Add(definition);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return definitions;
    }

    /// <summary>把文件形状装配成定义，名字与分组拼出的路径和参数的非法项在这层先给出，模板合法性单独校验。</summary>
    private static ErrorOr<CommandToolDefinition> ToDefinition(CommandToolDto dto, string workDirectory)
    {
        List<Error> errors = [];
        string? toolName = string.IsNullOrWhiteSpace(dto.Name) ? null : dto.Name;
        string name = toolName ?? "(未命名)";

        if (toolName is null)
        {
            errors.Add(CommandToolErrors.Invalid(name, "工具名不能为空。"));
        }

        ErrorOr<IReadOnlyList<CommandToolTemplateItem>> template = ToTemplateItems(name, dto.Template);
        if (template.IsError)
        {
            errors.AddRange(template.ErrorsOrEmptyList);
        }

        string? path = PathOf(dto);
        if (path is { } value && ToolPath.InvalidReason(value) is { } reason)
        {
            errors.Add(CommandToolErrors.Invalid(name, reason));
        }

        if (dto.OutputLimit is { } outputLimit && outputLimit < 1)
        {
            errors.Add(CommandToolErrors.Invalid(name, "OutputLimit 必须是正整数。"));
        }

        if (dto.TimeoutSeconds is { } timeout && timeout < 1)
        {
            errors.Add(CommandToolErrors.Invalid(name, "TimeoutSeconds 必须是正整数。"));
        }
        else if (dto.TimeoutSeconds > CommandToolTemplate.MaxTimeoutSeconds)
        {
            errors.Add(CommandToolErrors.Invalid(name, $"TimeoutSeconds 不能超过 {CommandToolTemplate.MaxTimeoutSeconds} 秒。"));
        }

        ErrorOr<IReadOnlyList<string>> variables = ToVariables(name, dto.Variables, dto.WorkingPath);
        if (variables.IsError)
        {
            errors.AddRange(variables.ErrorsOrEmptyList);
        }

        if (dto.WorkingPath is { } workingPath && string.IsNullOrWhiteSpace(workingPath))
        {
            errors.Add(CommandToolErrors.Invalid(name, "WorkingPath 不能是空白。"));
        }

        ErrorOr<IReadOnlyList<CommandToolParameter>> parameters = ToParameters(name, dto.Parameters, workDirectory);
        if (parameters.IsError)
        {
            errors.AddRange(parameters.ErrorsOrEmptyList);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        string toolPath = path ?? throw new InvalidOperationException($"工具 {name} 没有路径。");

        return new CommandToolDefinition(
            new ToolPath(toolPath),
            dto.Description ?? $"执行命令 {name}",
            parameters.Value,
            template.Value,
            dto.WorkingPath,
            dto.TimeoutSeconds ?? CommandToolTemplate.DefaultTimeoutSeconds,
            dto.OutputLimit ?? CommandToolTemplate.DefaultOutputLimit,
            variables.Value);
    }

    /// <summary>读出路径变量名并并入 WorkingPath 的占位符，校验非空、不含空白与花括号、同一工具内唯一。</summary>
    private static ErrorOr<IReadOnlyList<string>> ToVariables(
        string tool,
        List<string>? names,
        string? workingPath)
    {
        List<Error> errors = [];
        List<string> variables = [];
        HashSet<string> seen = [];

        void Add(string name)
        {
            if (PathTemplate.InvalidNameReason(name, "路径") is { } reason)
            {
                errors.Add(CommandToolErrors.Invalid(tool, reason));
                return;
            }

            if (!seen.Add(name))
            {
                return;
            }

            variables.Add(name);
        }

        foreach (string name in names ?? [])
        {
            if (seen.Contains(name))
            {
                errors.Add(CommandToolErrors.Invalid(tool, $"路径变量名 {name} 重复。"));
                continue;
            }

            Add(name);
        }

        foreach (string name in PathTemplate.Placeholders(workingPath ?? string.Empty))
        {
            Add(name);
        }

        return errors.Count > 0 ? errors : variables;
    }

    /// <summary>名字与可选分组拼出的工具路径，名字未给时为空。</summary>
    private static string? PathOf(CommandToolDto dto)
    {
        if (dto.Name is not { } name || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return dto.Group is { Length: > 0 } group ? $"{group}/{name}" : name;
    }

    /// <summary>装配参数声明：名字不能为空、不能含空白与花括号、不能重复；参数形态来自文件里的开关组合，非法组合在装配时拒绝；
    /// 路径规则条目必须是工作路径内的相对路径。</summary>
    private static ErrorOr<IReadOnlyList<CommandToolParameter>> ToParameters(
        string tool,
        List<CommandParameterDto>? dtos,
        string workDirectory)
    {
        List<Error> errors = [];
        List<CommandToolParameter> parameters = [];
        HashSet<string> names = [];

        foreach (CommandParameterDto dto in dtos ?? [])
        {
            if (dto is null)
            {
                errors.Add(CommandToolErrors.Invalid(tool, "参数条目是 null。"));
                continue;
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                errors.Add(CommandToolErrors.Invalid(tool, "参数名不能为空。"));
                continue;
            }

            if (dto.Name.Any(char.IsWhiteSpace) || dto.Name.Contains('{') || dto.Name.Contains('}'))
            {
                errors.Add(CommandToolErrors.Invalid(tool, $"参数名 {dto.Name} 不能含空白与花括号。"));
                continue;
            }

            if (!names.Add(dto.Name))
            {
                errors.Add(CommandToolErrors.Invalid(tool, $"参数名 {dto.Name} 重复。"));
                continue;
            }

            ErrorOr<CommandToolParameter> converted = ToParameter(tool, dto.Name, dto, workDirectory);
            if (converted.IsError)
            {
                errors.AddRange(converted.ErrorsOrEmptyList);
                continue;
            }

            parameters.Add(converted.Value);
        }

        return errors.Count > 0 ? errors : parameters;
    }

    /// <summary>按开关组合装配一个参数：布尔、路径、列表与文本各自成为独立形态，互斥组合与默认值规则在此拒绝。</summary>
    private static ErrorOr<CommandToolParameter> ToParameter(
        string tool,
        string name,
        CommandParameterDto dto,
        string workDirectory)
    {
        string description = dto.Description ?? $"参数 {name}";

        if (dto.Flag)
        {
            if (dto.List)
            {
                return CommandToolErrors.Invalid(tool, $"参数 {name} 不能同时是布尔与列表。");
            }

            if (dto.Path)
            {
                return CommandToolErrors.Invalid(tool, $"参数 {name} 不能同时是布尔与路径。");
            }

            if (dto.Required)
            {
                return CommandToolErrors.Invalid(tool, $"参数 {name} 是布尔开关，不能是必填参数。");
            }

            if (dto.AllowLeadingDash)
            {
                return CommandToolErrors.Invalid(tool, $"参数 {name} 是布尔开关，不取文本值，不能允许 - 开头的实参。");
            }

            if (dto.Default is not { } defaultFlag)
            {
                return CommandToolErrors.Invalid(tool, $"布尔参数 {name} 必须给出默认值。");
            }

            return CommandToolParameter.Flag(new ToolName(name), description, defaultFlag);
        }

        if (dto.Default is not null)
        {
            return CommandToolErrors.Invalid(tool, $"参数 {name} 不是布尔参数，不能配置默认值。");
        }

        if (!dto.Path && (dto.Allow is not null || dto.Deny is not null))
        {
            return CommandToolErrors.Invalid(tool, $"参数 {name} 不是路径参数，不能配置 Allow 与 Deny。");
        }

        if (dto.Path)
        {
            if (dto.AllowLeadingDash)
            {
                return CommandToolErrors.Invalid(tool, $"路径参数 {name} 不能允许以 - 开头的实参。");
            }

            ErrorOr<ToolPathAccess> access = ToPathAccess(tool, dto, workDirectory);
            if (access.IsError)
            {
                return access.ErrorsOrEmptyList;
            }

            return dto.List
                ? CommandToolParameter.PathList(new ToolName(name), description, dto.Required, access.Value)
                : CommandToolParameter.Path(new ToolName(name), description, dto.Required, access.Value);
        }

        return dto.List
            ? CommandToolParameter.TextList(new ToolName(name), description, dto.Required, dto.AllowLeadingDash)
            : CommandToolParameter.Text(new ToolName(name), description, dto.Required, dto.AllowLeadingDash);
    }

    /// <summary>装配路径准入规则：白名单与黑名单的条目各自校验，错误一次给出。</summary>
    private static ErrorOr<ToolPathAccess> ToPathAccess(string tool, CommandParameterDto dto, string workDirectory)
    {
        List<Error> errors = [];
        List<string> allow = Entries(tool, "Allow", dto.Allow, workDirectory, errors);
        List<string> deny = Entries(tool, "Deny", dto.Deny, workDirectory, errors);

        return errors.Count > 0 ? errors : new ToolPathAccess(allow, deny);
    }

    /// <summary>校验路径规则条目：非空、可解析、相对于工作路径、不含 ..。条目按工作路径解析，装载期不能确定最终目录。</summary>
    private static List<string> Entries(
        string tool,
        string field,
        List<string>? entries,
        string workDirectory,
        List<Error> errors)
    {
        if (entries is null)
        {
            return [];
        }

        foreach (string entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                errors.Add(CommandToolErrors.Invalid(tool, $"{field} 条目不能为空。"));
                continue;
            }

            try
            {
                _ = Path.GetFullPath(entry, workDirectory);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException)
            {
                errors.Add(CommandToolErrors.Invalid(tool, $"{field} 条目 {entry} 无法解析为路径。"));
                continue;
            }

            if (Path.IsPathFullyQualified(entry) || entry[0] is '/' or '\\')
            {
                errors.Add(CommandToolErrors.Invalid(tool, $"{field} 条目 {entry} 必须是工作路径内的相对路径。"));
                continue;
            }

            if (entry.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.None)
                .Any(segment => segment == ".."))
            {
                errors.Add(CommandToolErrors.Invalid(tool, $"{field} 条目 {entry} 不能含 ..。"));
            }
        }

        return entries;
    }

    /// <summary>装配模板参数项：字符串项要求非空白，对象项要求 Text 与 When 都给出且无未知字段。</summary>
    private static ErrorOr<IReadOnlyList<CommandToolTemplateItem>> ToTemplateItems(string tool, List<JsonElement>? elements)
    {
        if (elements is not { Count: > 0 })
        {
            return [CommandToolErrors.Invalid(tool, "模板不能为空。")];
        }

        List<Error> errors = [];
        List<CommandToolTemplateItem> items = [];

        foreach (JsonElement element in elements)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    string text = element.GetString() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        errors.Add(CommandToolErrors.Invalid(tool, "模板项不能为空字符串。"));
                        break;
                    }

                    items.Add(new CommandToolTemplateItem(text, When: null));
                    break;

                case JsonValueKind.Null or JsonValueKind.Undefined:
                    errors.Add(CommandToolErrors.Invalid(tool, "模板项不能是 null。"));
                    break;

                case JsonValueKind.Object:
                    ErrorOr<CommandToolTemplateItem> item = ToTemplateItem(tool, element);
                    if (item.IsError)
                    {
                        errors.AddRange(item.ErrorsOrEmptyList);
                        break;
                    }

                    items.Add(item.Value);
                    break;

                default:
                    errors.Add(CommandToolErrors.Invalid(tool, "模板项必须是字符串或 {Text, When} 对象。"));
                    break;
            }
        }

        return errors.Count > 0 ? errors : items;
    }
    /// <summary>装配一个模板参数项对象：只允许 Text 与 When 字段，两个字段都必须给出。</summary>
    private static ErrorOr<CommandToolTemplateItem> ToTemplateItem(string tool, JsonElement element)
    {
        List<Error> errors = [];
        string? text = null;
        JsonElement when = default;

        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (property.Name.Equals("Text", StringComparison.OrdinalIgnoreCase))
            {
                text = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
            }
            else if (property.Name.Equals("When", StringComparison.OrdinalIgnoreCase))
            {
                when = property.Value;
            }
            else
            {
                errors.Add(CommandToolErrors.Invalid(tool, $"模板参数项不能含未知字段 {property.Name}。"));
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return [CommandToolErrors.Invalid(tool, "模板参数项必须给出 Text。")];
        }

        if (when.ValueKind is JsonValueKind.Undefined)
        {
            return [CommandToolErrors.Invalid(tool, "模板参数项必须给出 When。")];
        }

        ErrorOr<ICommandToolCondition> condition = ToCondition(tool, when);
        if (condition.IsError)
        {
            return condition.ErrorsOrEmptyList;
        }

        return new CommandToolTemplateItem(text, condition.Value);
    }

    /// <summary>装配出现条件：原子判断给出 Parameter 与 Is 或 Flag，组合给出 All、Any 或 Not 之一。</summary>
    private static ErrorOr<ICommandToolCondition> ToCondition(string tool, JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return [CommandToolErrors.Invalid(tool, "模板参数项的出现条件必须是对象。")];
        }

        List<Error> errors = [];
        IGrouping<string, JsonProperty>[] groups =
            [.. element.EnumerateObject().GroupBy(property => property.Name, StringComparer.OrdinalIgnoreCase)];

        errors.AddRange(groups
            .Where(group => group.Count() > 1)
            .Select(group => CommandToolErrors.Invalid(tool, $"出现条件含重复字段 {group.Key}。")));

        Dictionary<string, JsonElement> properties = groups
            .ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.OrdinalIgnoreCase);

        string[] allowed = ["Parameter", "Is", "Flag", "All", "Any", "Not"];
        errors.AddRange(properties.Keys
            .Where(name => !allowed.Contains(name, StringComparer.OrdinalIgnoreCase))
            .Select(name => CommandToolErrors.Invalid(tool, $"出现条件不能含未知字段 {name}。")));

        if (errors.Count > 0)
        {
            return errors;
        }

        bool hasParameter = properties.ContainsKey("Parameter");
        bool hasPresence = properties.ContainsKey("Is");
        bool hasFlag = properties.ContainsKey("Flag");
        bool hasAll = properties.ContainsKey("All");
        bool hasAny = properties.ContainsKey("Any");
        bool hasNot = properties.ContainsKey("Not");
        bool atom = hasParameter || hasPresence || hasFlag;
        int forms = (atom ? 1 : 0) + (hasAll ? 1 : 0) + (hasAny ? 1 : 0) + (hasNot ? 1 : 0);

        if (forms != 1)
        {
            return
            [
                CommandToolErrors.Invalid(
                    tool,
                    "出现条件必须给出 Parameter 与 Is，或 Parameter 与 Flag，或 All、Any、Not 之一。"),
            ];
        }

        if (atom)
        {
            return ToAtomCondition(tool, properties);
        }

        if (hasNot)
        {
            ErrorOr<ICommandToolCondition> operand = ToCondition(tool, properties["Not"]);
            if (operand.IsError)
            {
                return operand.ErrorsOrEmptyList;
            }

            return new CommandToolNotCondition(operand.Value);
        }

        return ToCombinedCondition(tool, hasAll, properties[hasAll ? "All" : "Any"]);
    }
    /// <summary>装配一个参数的原子判断：Parameter 必须给出，Is 与 Flag 恰好给出一个。</summary>
    private static ErrorOr<ICommandToolCondition> ToAtomCondition(
        string tool,
        Dictionary<string, JsonElement> properties)
    {
        if (!properties.TryGetValue("Parameter", out JsonElement parameter))
        {
            return [CommandToolErrors.Invalid(tool, "出现条件必须给出 Parameter。")];
        }

        string? name = parameter.ValueKind == JsonValueKind.String ? parameter.GetString() : null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return [CommandToolErrors.Invalid(tool, "出现条件的 Parameter 不能为空。")];
        }

        bool hasPresence = properties.TryGetValue("Is", out JsonElement presenceValue);
        bool hasFlag = properties.TryGetValue("Flag", out JsonElement flagValue);

        if (hasPresence && hasFlag)
        {
            return [CommandToolErrors.Invalid(tool, "出现条件不能同时给出 Is 与 Flag。")];
        }

        if (!hasPresence && !hasFlag)
        {
            return [CommandToolErrors.Invalid(tool, "出现条件必须同时给出 Parameter 与 Is，或 Parameter 与 Flag。")];
        }

        if (hasPresence)
        {
            if (!TryParsePresence(presenceValue, out CommandToolPresence presence))
            {
                string text = presenceValue.ValueKind == JsonValueKind.String
                    ? presenceValue.GetString() ?? string.Empty
                    : presenceValue.GetRawText();

                return [CommandToolErrors.Invalid(tool, $"出现条件的 Is {text} 无效，只能是 Missing 或 Given。")];
            }

            return new CommandToolPresenceCondition(new ToolName(name), presence);
        }

        if (flagValue.ValueKind is not JsonValueKind.True and not JsonValueKind.False)
        {
            return [CommandToolErrors.Invalid(tool, "出现条件的 Flag 必须是 true 或 false。")];
        }

        return new CommandToolFlagCondition(new ToolName(name), flagValue.GetBoolean());
    }

    /// <summary>装配 All 或 Any 的组合判断：子条件逐个装配，任一失败时一次给出全部错误。</summary>
    private static ErrorOr<ICommandToolCondition> ToCombinedCondition(
        string tool,
        bool isAll,
        JsonElement element)
    {
        string name = isAll ? "All" : "Any";
        if (element.ValueKind != JsonValueKind.Array)
        {
            return [CommandToolErrors.Invalid(tool, $"出现条件的 {name} 必须是数组。")];
        }

        List<Error> errors = [];
        IReadOnlyList<ErrorOr<ICommandToolCondition>> parsed =
            [.. element.EnumerateArray().Select(item => ToCondition(tool, item))];

        errors.AddRange(parsed
            .Where(result => result.IsError)
            .SelectMany(result => result.ErrorsOrEmptyList));

        List<ICommandToolCondition> conditions =
            [.. parsed.Where(result => !result.IsError).Select(result => result.Value)];

        if (errors.Count > 0)
        {
            return errors;
        }

        if (conditions.Count == 0)
        {
            return [CommandToolErrors.Invalid(tool, $"出现条件的 {name} 不能为空。")];
        }

        if (isAll)
        {
            return new CommandToolAllCondition(conditions);
        }

        return new CommandToolAnyCondition(conditions);
    }

    /// <summary>给出判断按名称忽略大小写解析。</summary>
    private static bool TryParsePresence(JsonElement element, out CommandToolPresence presence)
    {
        presence = default;
        if (element.ValueKind != JsonValueKind.String || element.GetString() is not { } text)
        {
            return false;
        }

        CommandToolPresence[] matches =
        [
            .. Enum.GetValues<CommandToolPresence>()
                .Where(candidate => string.Equals(candidate.ToString(), text, StringComparison.OrdinalIgnoreCase)),
        ];

        if (matches.Length == 0)
        {
            return false;
        }

        presence = matches[0];

        return true;
    }
}
