namespace Kuroe.Host.Ability.Tool.Implementation.Command.Shared;

/// <summary>模板里的一个参数项。<see cref="Text"/> 是命令行文字，可含 {参数名} 占位符；
/// <see cref="When"/> 是出现条件，为空时始终出现。</summary>
/// <param name="Text">命令行文字。</param>
/// <param name="When">出现条件，null 表示始终出现。</param>
public sealed record CommandToolTemplateItem(string Text, ICommandToolCondition? When)
{
    /// <summary>按单个参数的给出判断建立参数项。</summary>
    /// <param name="Text">命令行文字。</param>
    /// <param name="Parameter">参数名。</param>
    /// <param name="Presence">给出判断。</param>
    public CommandToolTemplateItem(string Text, ToolName Parameter, CommandToolPresence Presence)
        : this(Text, new CommandToolPresenceCondition(Parameter, Presence))
    {
    }
}