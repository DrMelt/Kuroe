using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;
using Kuroe.Host.Platform;
using Process;

namespace Kuroe.Host.Ability.Tool.Implementation.Command;

/// <summary>命令模板工具：按配置定义声明一个可调用的函数，调用体在执行目录执行命令并把输出写回模型。</summary>
public sealed class CommandTool
{
    /// <summary>用单工具绑定与工作区根建立工具。</summary>
    public CommandTool(CommandToolDefinition definition, ToolBinding context, string workspaceRoot)
        : this(definition, context, workspaceRoot, new ProcessRunner())
    {
    }

    /// <summary>用工作区根建立工具。</summary>
    public CommandTool(CommandToolDefinition definition, string workspaceRoot)
        : this(definition, workspaceRoot, new ProcessRunner())
    {
    }

    /// <summary>用给定的进程执行建立工具，路径由工具自行读取。</summary>
    /// <param name="definition">命令定义。</param>
    /// <param name="context">工具绑定视图。</param>
    /// <param name="workspaceRoot">工作区根目录。</param>
    /// <param name="process">命令进程的执行边界。</param>
    public CommandTool(
        CommandToolDefinition definition,
        ToolBinding context,
        string workspaceRoot,
        IProcessRunner process)
        : this(definition, context.Variable, workspaceRoot, process)
    {
    }

    /// <summary>用工作区根与进程执行建立工具，路径变量 root 取工作区根。</summary>
    public CommandTool(
        CommandToolDefinition definition,
        string workspaceRoot,
        IProcessRunner process)
        : this(definition, RootVariable(workspaceRoot), workspaceRoot, process)
    {
    }

    private CommandTool(
        CommandToolDefinition definition,
        Func<string, string?> variableText,
        string workspaceRoot,
        IProcessRunner process)
    {
        CommandToolRunner runner = new(definition, variableText, workspaceRoot, process);
        Function = ToolFunction.Bind(definition.Definition, CommandToolJson.Default.CommandToolInput, runner.Execute);
    }

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>没有执行映射时的变量读取，路径变量 root 取工作区根。</summary>
    private static Func<string, string?> RootVariable(string workspaceRoot) =>
        name => name == PathVariables.RootName ? workspaceRoot : null;
}
