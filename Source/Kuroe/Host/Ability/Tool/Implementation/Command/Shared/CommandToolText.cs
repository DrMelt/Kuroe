using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Shared;

/// <summary>命令模板工具的参数文本：文本与文本列表可以展开，布尔只用于出现条件，其余形态不能展开。</summary>
public static class CommandToolText
{
    /// <summary>参数这次调用给出的命令行文本。布尔参数不取文本值。</summary>
    public static IReadOnlyList<string> Values(CommandToolParameter parameter, ToolArguments arguments)
    {
        if (parameter.Parameter.Shape is IToolTextParameter text)
        {
            return text.Values(parameter.Name, arguments);
        }

        if (parameter.Parameter.Shape is IToolFlagParameter)
        {
            return [];
        }

        throw new InvalidOperationException($"参数 {parameter.Name.Value} 不能展开为命令文本。");
    }
}
