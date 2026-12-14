using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

/// <summary>命令定义的模板一致性：模板、参数声明与路径变量必须互相吻合。</summary>
public static class CommandToolValidation
{
    /// <summary>模板与参数声明的不一致原因，按声明顺序给出。</summary>
    public static IReadOnlyList<string> TemplateReasons(CommandToolDefinition definition)
    {
        List<string> reasons = [];
        IReadOnlyList<CommandToolParameter> parameters = definition.Parameters;
        IReadOnlyList<string> variables = definition.PathVariables;
        IReadOnlyList<CommandToolTemplateItem> template = definition.Template;
        IReadOnlyList<string> placeholders = [.. CommandToolTemplate.PlaceholdersOf(template)];
        HashSet<ToolName> referenced = [];

        reasons.AddRange(variables
            .Where(variable => parameters.Any(parameter => parameter.Name.Value == variable))
            .Select(variable => $"路径变量 {variable} 与参数同名。"));

        foreach (CommandToolTemplateItem item in template)
        {
            if (item.When is { } when)
            {
                reasons.AddRange(ConditionReasons(when, parameters, referenced));
            }
        }

        reasons.AddRange(placeholders
            .Where(placeholder => !variables.Contains(placeholder)
                && parameters.All(parameter => parameter.Name.Value != placeholder))
            .Select(placeholder => $"模板占位符 {{{placeholder}}} 没有对应的参数或路径变量声明。"));

        IReadOnlyList<string> workingPathVariables =
            [.. PathTemplate.Placeholders(definition.WorkingPath ?? string.Empty)];
        reasons.AddRange(workingPathVariables
            .Where(variable => parameters.Any(parameter => parameter.Name.Value == variable))
            .Select(variable => $"WorkingPath 的占位符 {{{variable}}} 是参数，不能作为程序工作目录。"));
        reasons.AddRange(workingPathVariables
            .Where(variable => !variables.Contains(variable))
            .Select(variable => $"WorkingPath 的占位符 {{{variable}}} 没有对应的路径变量声明。"));

        if (definition.WorkingPath is { Length: > 0 } workingPath && string.IsNullOrWhiteSpace(workingPath))
        {
            reasons.Add("WorkingPath 不能是空白。");
        }

        reasons.AddRange(variables
            .Where(variable => !placeholders.Contains(variable)
                && !workingPathVariables.Contains(variable))
            .Select(variable => $"路径变量 {variable} 没有被模板或 WorkingPath 引用。"));

        reasons.AddRange(definition.ParameterGroups.SelectMany(group => GroupReasons(group, parameters)));

        reasons.AddRange(parameters
            .Where(parameter => parameter.IsText && !placeholders.Contains(parameter.Name.Value))
            .Select(parameter => $"参数 {parameter.Name.Value} 已声明但没有出现在模板里。"));

        reasons.AddRange(parameters
            .Where(parameter => parameter.IsFlag && placeholders.Contains(parameter.Name.Value))
            .Select(parameter => $"布尔参数 {parameter.Name.Value} 只能作为出现条件，不能写成占位符。"));

        reasons.AddRange(parameters
            .Where(parameter => parameter.IsFlag && !referenced.Contains(parameter.Name))
            .Select(parameter => $"布尔参数 {parameter.Name.Value} 没有被任何模板项的出现条件引用。"));

        return reasons;
    }

    /// <summary>一条互斥参数组的不一致原因：组不能为空，参数不能重复且必须已声明。</summary>
    private static List<string> GroupReasons(
        CommandToolParameterGroup group,
        IReadOnlyList<CommandToolParameter> parameters)
    {
        List<string> reasons = [];

        if (group.Parameters.Count == 0)
        {
            reasons.Add("互斥参数组不能为空。");
        }

        reasons.AddRange(group.Parameters
            .GroupBy(name => name)
            .Where(names => names.Count() > 1)
            .Select(names => $"互斥参数组含重复参数 {names.Key.Value}。"));
        reasons.AddRange(group.Parameters
            .Where(name => parameters.All(parameter => parameter.Name != name))
            .Select(name => $"互斥参数组含未声明的参数 {name.Value}。"));

        return reasons;
    }

    /// <summary>校验一组定义，任一不一致时抛出 <see cref="InvalidOperationException"/>。</summary>
    public static void EnsureValid(IEnumerable<CommandToolDefinition> definitions)
    {
        List<string> reasons =
        [
            .. definitions.SelectMany(definition =>
                TemplateReasons(definition)
                    .Select(reason => $"命令工具 {definition.Path.Value}：{reason}")),
        ];

        if (reasons.Count > 0)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, reasons));
        }
    }

    /// <summary>一条出现条件的不一致原因，并把叶子引用的参数登记到集合：引用的参数已声明，真假判断只用于布尔参数，组合不能为空。</summary>
    private static List<string> ConditionReasons(
        ICommandToolCondition condition,
        IReadOnlyList<CommandToolParameter> parameters,
        HashSet<ToolName> referenced)
    {
        List<string> reasons = [];

        foreach (ICommandToolCondition node in Nodes(condition))
        {
            switch (node)
            {
                case CommandToolPresenceCondition presence:
                    referenced.Add(presence.Parameter);
                    if (parameters.All(candidate => candidate.Name != presence.Parameter))
                    {
                        reasons.Add($"模板参数项的出现条件引用未声明的参数 {presence.Parameter.Value}。");
                    }

                    break;

                case CommandToolFlagCondition flag:
                    referenced.Add(flag.Parameter);
                    CommandToolParameter? parameter = parameters.FirstOrDefault(candidate => candidate.Name == flag.Parameter);
                    if (parameter is null)
                    {
                        reasons.Add($"模板参数项的出现条件引用未声明的参数 {flag.Parameter.Value}。");
                    }
                    else if (!parameter.IsFlag)
                    {
                        reasons.Add($"参数 {flag.Parameter.Value} 不是布尔参数，不能判断真假。");
                    }

                    break;

                case CommandToolAllCondition { Conditions.Count: 0 }:
                case CommandToolAnyCondition { Conditions.Count: 0 }:
                    reasons.Add("模板参数项的出现条件组合不能为空。");
                    break;
            }
        }

        return reasons;
    }

    /// <summary>条件树里的全部节点，按出现顺序。</summary>
    private static IEnumerable<ICommandToolCondition> Nodes(ICommandToolCondition condition) =>
        condition switch
        {
            CommandToolAllCondition all => [condition, .. all.Conditions.SelectMany(Nodes)],
            CommandToolAnyCondition any => [condition, .. any.Conditions.SelectMany(Nodes)],
            CommandToolNotCondition not => [condition, .. Nodes(not.Condition)],
            _ => [condition],
        };
}
