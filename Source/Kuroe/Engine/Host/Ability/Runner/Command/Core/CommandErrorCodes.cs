namespace Kuroe.Host.Ability.Runner.Command;

/// <summary>命令执行器与命令变量解析的错误码。</summary>
public static class CommandErrorCodes
{
    /// <summary>命令执行失败：非零退出码、超时或启动失败。</summary>
    public const string Failed = "Command.Failed";

    /// <summary>命令变量的路径解析失败。</summary>
    public const string Path = "Command.Path";

    /// <summary>命令参数展开失败。</summary>
    public const string Argument = "Command.Argument";
}
