namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

/// <summary>命令模板工具的参数文本：文本与文本列表可以展开，布尔只用于出现条件。</summary>
public static class CommandToolText
{
    /// <summary>参数这次调用给出的命令行文本。布尔参数不取文本值。</summary>
    public static IReadOnlyList<string> Values(CommandToolParameter parameter, CommandToolInput arguments) =>
        parameter.Values(arguments);
}
