using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Shared;

/// <summary>命令工具的配置定义：路径、说明、参数、命令模板与执行参数。模板的每一项是一个参数项，
/// 里面的 {参数名} 是占位符，列表参数按元素重复整个参数项；函数定义按这些数据交给工具契约。</summary>
/// <param name="Path">函数在工具层级里的完整路径。</param>
/// <param name="Description">给模型的说明。</param>
/// <param name="Parameters">命令参数声明，含核心参数与命令规则。</param>
/// <param name="Template">命令行模板，数组每一项是一个参数项。</param>
/// <param name="WorkingPath">程序工作目录的模板，可含路径变量；缺省时取路径变量 root 的值，没有时取工作区根。</param>
/// <param name="TimeoutSeconds">命令超时秒数。</param>
/// <param name="OutputLimit">命令输出上限。</param>
/// <param name="Variables">路径变量名，值由使用处的端口映射提供。</param>
/// <param name="Groups">互斥参数组，缺省时组内参数可以任意组合。</param>
public sealed record CommandToolDefinition(
    ToolPath Path,
    string Description,
    IReadOnlyList<CommandToolParameter> Parameters,
    IReadOnlyList<CommandToolTemplateItem> Template,
    string? WorkingPath = null,
    int TimeoutSeconds = CommandToolTemplate.DefaultTimeoutSeconds,
    int OutputLimit = CommandToolTemplate.DefaultOutputLimit,
    IReadOnlyList<string>? Variables = null,
    IReadOnlyList<CommandToolParameterGroup>? Groups = null)
{
    /// <summary>路径变量名集合，未声明时为空。</summary>
    public IReadOnlyList<string> PathVariables => Variables ?? [];

    /// <summary>互斥参数组，未声明时为空。</summary>
    public IReadOnlyList<CommandToolParameterGroup> ParameterGroups => Groups ?? [];

    /// <summary>模型输入 schema：按命令参数声明拼装对象 schema。</summary>
    public ToolInputSchema InputSchema
    {
        get
        {
            using MemoryStream buffer = new();
            using (Utf8JsonWriter writer = new(buffer))
            {
                writer.WriteStartObject();
                writer.WriteString("type", "object");
                writer.WriteStartObject("properties");
                foreach (CommandToolParameter parameter in Parameters)
                {
                    writer.WritePropertyName(parameter.Name.Value);
                    parameter.WriteSchema(writer);
                }

                writer.WriteEndObject();
                if (Parameters.Any(parameter => parameter.Required))
                {
                    writer.WriteStartArray("required");
                    foreach (CommandToolParameter parameter in Parameters.Where(parameter => parameter.Required))
                    {
                        writer.WriteStringValue(parameter.Name.Value);
                    }

                    writer.WriteEndArray();
                }

                writer.WriteEndObject();
            }

            using JsonDocument document = JsonDocument.Parse(buffer.ToArray());

            return ToolInputSchema.FromJson(document.RootElement);
        }
    }

    /// <summary>交给工具契约的函数定义：路径、说明、输入 schema、返回 schema、变量与工作路径。</summary>
    public ToolDefinition Definition => ToolDefinition.WithData(
        Path,
        Description,
        InputSchema,
        CommandToolJson.Default.CommandToolData,
        PathVariables,
        WorkingPath);

    /// <summary>按模板与实参展开命令行，第一项是程序本身。返回非空表示实参缺项或模板不合法。</summary>
    public ErrorOr<IReadOnlyList<string>> CommandLine(CommandToolInput arguments) =>
        CommandLine(arguments, new Dictionary<string, string>());

    /// <summary>按模板、实参与路径变量展开命令行，变量优先于同名参数声明。第一项是程序本身。</summary>
    public ErrorOr<IReadOnlyList<string>> CommandLine(
        CommandToolInput arguments,
        IReadOnlyDictionary<string, string> variables)
    {
        var argv = new List<string>();

        if (MissingRequired(arguments) is { } missing)
        {
            return missing;
        }

        if (GroupConflict(arguments) is { } conflict)
        {
            return conflict;
        }

        foreach (CommandToolTemplateItem item in Template)
        {
            Error? rejected = ExpandItem(Parameters, arguments, variables, item, argv);
            if (rejected is not null)
            {
                return rejected.Value;
            }
        }

        if (argv.Count == 0)
        {
            return ToolErrors.Argument("模板展开后没有任何可执行的程序。");
        }

        return argv;
    }

    /// <summary>必填参数缺省时的第一条拒绝错误。</summary>
    private Error? MissingRequired(CommandToolInput arguments) =>
        Parameters
            .Where(parameter => parameter.Required && !parameter.HasValue(arguments))
            .Select(parameter => (Error?)ToolErrors.Argument($"缺少参数 {parameter.Name.Value}。"))
            .FirstOrDefault();

    /// <summary>互斥参数组至多给出一个参数。</summary>
    private Error? GroupConflict(CommandToolInput arguments)
    {
        foreach (CommandToolParameterGroup group in ParameterGroups)
        {
            IReadOnlyList<string> given =
            [
                .. group.Parameters
                    .Where(name => Parameters.FirstOrDefault(parameter => parameter.Name == name) is { } parameter
                        && parameter.HasValue(arguments))
                    .Select(name => name.Value),
            ];

            if (given.Count > 1)
            {
                return ToolErrors.Argument($"参数 {string.Join("、", given)} 只能给出一个。");
            }
        }

        return null;
    }

    /// <summary>展开一个参数项。出现条件不成立时整项消失，其余参数项按占位符展开。返回非空表示中断调用。</summary>
    private static Error? ExpandItem(
        IReadOnlyList<CommandToolParameter> parameters,
        CommandToolInput arguments,
        IReadOnlyDictionary<string, string> variables,
        CommandToolTemplateItem item,
        List<string> argv)
    {
        if (item.When is { } when && !when.Holds(arguments, parameters))
        {
            return null;
        }

        if (CommandToolTemplate.PlaceholdersOf(item.Text).Count == 0)
        {
            argv.Add(item.Text);

            return null;
        }

        return ExpandToken(parameters, arguments, variables, item, argv);
    }

    /// <summary>展开一个含占位符的参数项。变量优先，其次才是参数声明。列表参数按索引配对后重复整个参数项。
    /// 展开后追加参数项，返回非空表示中断调用。</summary>
    private static Error? ExpandToken(
        IReadOnlyList<CommandToolParameter> parameters,
        CommandToolInput arguments,
        IReadOnlyDictionary<string, string> variables,
        CommandToolTemplateItem item,
        List<string> argv)
    {
        string token = item.Text;
        MatchCollection matches = CommandToolTemplate.Matches(token);

        // 独立占位符：整个参数项就是 {name}。
        if (matches.Count == 1 && matches[0].Index == 0 && matches[0].Length == token.Length)
        {
            string name = matches[0].Groups[1].Value;
            if (variables.TryGetValue(name, out string? variable))
            {
                argv.Add(variable);

                return null;
            }

            CommandToolParameter? parameter = parameters.FirstOrDefault(candidate => candidate.Name.Value == name);
            if (parameter is null)
            {
                return ToolErrors.Internal($"模板占位符 {{{name}}} 没有对应参数声明。");
            }

            if (parameter.IsList)
            {
                List<string> values = [.. CommandToolText.Values(parameter, arguments)];
                if (values.Count == 0)
                {
                    return null;
                }

                foreach (string value in values)
                {
                    Error? rejectedValue = CheckLeadingDash(parameter, value);
                    if (rejectedValue is not null)
                    {
                        return rejectedValue;
                    }
                }

                argv.AddRange(values);

                return null;
            }

            IReadOnlyList<string> single = CommandToolText.Values(parameter, arguments);
            if (single.Count == 0)
            {
                return null;
            }

            string text = single[0];
            Error? rejectedText = CheckLeadingDash(parameter, text);
            if (rejectedText is not null)
            {
                return rejectedText;
            }

            argv.Add(text);

            return null;
        }

        // 内嵌占位符：变量与标量按一次求值，列表参数按索引配对后重复整个参数项。
        Dictionary<string, string> constantValues = new(variables);
        List<(string Name, CommandToolParameter Parameter)> listParameters = [];

        foreach (Match match in matches)
        {
            string name = match.Groups[1].Value;
            if (variables.ContainsKey(name))
            {
                continue;
            }

            CommandToolParameter? parameter = parameters.FirstOrDefault(candidate => candidate.Name.Value == name);
            if (parameter is null)
            {
                return ToolErrors.Internal($"模板占位符 {{{name}}} 没有对应参数声明。");
            }

            if (parameter.IsList)
            {
                if (listParameters.All(candidate => candidate.Name != name))
                {
                    listParameters.Add((name, parameter));
                }

                continue;
            }

            IReadOnlyList<string> values = CommandToolText.Values(parameter, arguments);
            if (values.Count == 0)
            {
                continue;
            }

            string value = values[0];
            Error? rejectedValue = CheckLeadingDash(parameter, value);
            if (rejectedValue is not null)
            {
                return rejectedValue;
            }

            constantValues[name] = value;
        }

        if (listParameters.Count == 0)
        {
            string expanded = ExpandText(token, matches, constantValues);
            if (expanded.Length > 0)
            {
                argv.Add(expanded);
            }

            return null;
        }

        foreach (Match match in matches)
        {
            string name = match.Groups[1].Value;
            if (variables.ContainsKey(name) || listParameters.Any(candidate => candidate.Name == name))
            {
                continue;
            }

            if (!constantValues.ContainsKey(name)
                && parameters.Any(candidate => candidate.Name.Value == name))
            {
                return ToolErrors.Argument(
                    $"参数 {name} 缺失，不能与列表参数 {listParameters[0].Name} 在同一参数项展开。");
            }
        }

        List<List<string>> listValues = [];
        foreach ((_, CommandToolParameter parameter) in listParameters)
        {
            List<string> values = [.. CommandToolText.Values(parameter, arguments)];

            foreach (string value in values)
            {
                Error? rejectedValue = CheckLeadingDash(parameter, value);
                if (rejectedValue is not null)
                {
                    return rejectedValue;
                }
            }

            listValues.Add(values);
        }

        int count = listValues[0].Count;
        for (int index = 1; index < listValues.Count; index++)
        {
            if (listValues[index].Count != count)
            {
                return ToolErrors.Argument(
                    $"列表参数 {listParameters[0].Name} 与 {listParameters[index].Name} 的元素数量必须一致。");
            }
        }

        for (int index = 0; index < count; index++)
        {
            for (int position = 0; position < listParameters.Count; position++)
            {
                constantValues[listParameters[position].Name] = listValues[position][index];
            }

            string expanded = ExpandText(token, matches, constantValues);
            if (expanded.Length > 0)
            {
                argv.Add(expanded);
            }
        }

        return null;
    }

    /// <summary>按原匹配位置替换一次，替换值里的占位符不再展开。</summary>
    private static string ExpandText(string token, MatchCollection matches, Dictionary<string, string> values)
    {
        var expanded = new StringBuilder();
        int position = 0;

        foreach (Match match in matches)
        {
            expanded.Append(token, position, match.Index - position);

            string name = match.Groups[1].Value;
            if (values.TryGetValue(name, out string? value))
            {
                expanded.Append(value);
            }
            else
            {
                expanded.Append(match.Value);
            }

            position = match.Index + match.Length;
        }

        expanded.Append(token, position, token.Length - position);

        return expanded.ToString();
    }

    /// <summary>参数值不能以 - 开头，否则会被程序当成开关；声明允许的参数除外。</summary>
    private static Error? CheckLeadingDash(CommandToolParameter parameter, string value) =>
        !parameter.AllowLeadingDash && value.StartsWith('-')
            ? ToolErrors.Argument($"参数 {parameter.Name.Value} 的值不能以 - 开头。")
            : null;
}
