namespace Kuroe.Host.Ability.Tool.Implementation.Command.Contract;

/// <summary>模板里的一个参数项。<see cref="Text"/> 是命令行文字，可含 {参数名} 占位符；
/// <see cref="When"/> 是出现条件，为空时始终出现。</summary>
/// <param name="Text">命令行文字。</param>
/// <param name="When">出现条件，null 表示始终出现。</param>
public sealed record CommandToolTemplateItem(string Text, ICommandToolCondition? When);