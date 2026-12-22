using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

/// <summary>模板项的出现条件：对实参与命令参数声明的判断，可组合。叶子是给出判断或布尔判断，组合是全部、任一与取反。</summary>
public interface ICommandToolCondition
{
    /// <summary>按实参与命令参数声明判断条件是否成立。</summary>
    bool Holds(CommandToolInput arguments, IReadOnlyList<CommandToolParameter> parameters);
}

/// <summary>参数的给出判断。</summary>
public enum CommandToolPresence
{
    /// <summary>按参数声明的出现判断为缺省：未给出、JSON null 或空列表；布尔显式 false 算给出。</summary>
    Missing,

    /// <summary>按参数声明的出现判断为出现：有值、布尔显式给出或列表非空。</summary>
    Given,
}

/// <summary>一个参数的给出判断。</summary>
/// <param name="Parameter">参数名。</param>
/// <param name="Presence">给出判断。</param>
public sealed record CommandToolPresenceCondition(
    ToolName Parameter,
    CommandToolPresence Presence) : ICommandToolCondition
{
    /// <summary>参数已给出。</summary>
    public static CommandToolPresenceCondition Given(ToolName parameter) =>
        new(parameter, CommandToolPresence.Given);

    /// <summary>参数缺省。</summary>
    public static CommandToolPresenceCondition Missing(ToolName parameter) =>
        new(parameter, CommandToolPresence.Missing);

    /// <summary>按参数声明判断实参是否给出。</summary>
    public bool Holds(CommandToolInput arguments, IReadOnlyList<CommandToolParameter> parameters) =>
        Presence switch
        {
            CommandToolPresence.Missing => !IsPresent(arguments, parameters),
            CommandToolPresence.Given => IsPresent(arguments, parameters),
            _ => throw new InvalidOperationException($"未知的给出判断 {Presence}。"),
        };

    /// <summary>参数声明给出的值出现判断，缺少声明时退到实参出现判断。布尔为假也算出现。</summary>
    private bool IsPresent(CommandToolInput arguments, IReadOnlyList<CommandToolParameter> parameters) =>
        parameters.FirstOrDefault(parameter => parameter.Name == Parameter) is { } parameter
            ? parameter.IsPresent(arguments)
            : arguments.Has(Parameter);
}

/// <summary>一个布尔参数的取值判断。</summary>
/// <param name="Parameter">参数名。</param>
/// <param name="Value">期望的布尔值。</param>
public sealed record CommandToolFlagCondition(
    ToolName Parameter,
    bool Value) : ICommandToolCondition
{
    /// <summary>布尔参数为 true。</summary>
    public static CommandToolFlagCondition IsTrue(ToolName parameter) => new(parameter, true);

    /// <summary>布尔参数为 false。</summary>
    public static CommandToolFlagCondition IsFalse(ToolName parameter) => new(parameter, false);

    /// <summary>按实参与命令参数声明判断布尔值是否等于期望值，未给出时取声明默认值。</summary>
    public bool Holds(CommandToolInput arguments, IReadOnlyList<CommandToolParameter> parameters) =>
        (arguments.Flag(Parameter)
            ?? parameters.FirstOrDefault(parameter => parameter.Name == Parameter)?.DefaultFlag
            ?? false) == Value;
}

/// <summary>全部子条件都成立时才成立。</summary>
/// <param name="Conditions">子条件，按出现顺序。</param>
public sealed record CommandToolAllCondition(IReadOnlyList<ICommandToolCondition> Conditions) : ICommandToolCondition
{
    /// <summary>全部子条件都成立时成立。</summary>
    public bool Holds(CommandToolInput arguments, IReadOnlyList<CommandToolParameter> parameters) =>
        Conditions.All(condition => condition.Holds(arguments, parameters));
}

/// <summary>任一子条件成立即成立。</summary>
/// <param name="Conditions">子条件，按出现顺序。</param>
public sealed record CommandToolAnyCondition(IReadOnlyList<ICommandToolCondition> Conditions) : ICommandToolCondition
{
    /// <summary>任一子条件成立时成立。</summary>
    public bool Holds(CommandToolInput arguments, IReadOnlyList<CommandToolParameter> parameters) =>
        Conditions.Any(condition => condition.Holds(arguments, parameters));
}

/// <summary>子条件不成立时成立。</summary>
/// <param name="Condition">子条件。</param>
public sealed record CommandToolNotCondition(ICommandToolCondition Condition) : ICommandToolCondition
{
    /// <summary>子条件不成立时成立。</summary>
    public bool Holds(CommandToolInput arguments, IReadOnlyList<CommandToolParameter> parameters) =>
        !Condition.Holds(arguments, parameters);
}
