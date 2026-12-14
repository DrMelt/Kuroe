using Kuroe.FlowDescription.Compilation.Contract.NodeTypes;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.Host.Ability.Runner.Command;

namespace Kuroe.Host.Ability.Node.Command;

/// <summary>命令节点参数段的读取：Program 必填，工作路径保留原文，命令变量与解析边界由运行期使用。</summary>
internal static class CommandParameterReader
{
    /// <summary>读出程序、参数、工作路径、命令变量、超时、输出上限与退出码策略，缺失或非法时经 <paramref name="fail"/> 报出。</summary>
    internal static CommandExecutionParameters Read(
        IParameterReader values,
        ValidationMessageHandler fail,
        string rootDirectory)
    {
        IReadOnlyDictionary<string, string> variables = values.Mappings(CommandParameterNames.Variables);
        string? program = values.Text(CommandParameterNames.Program);
        if (string.IsNullOrWhiteSpace(program))
        {
            fail("命令执行节点必须声明 Program。");

            program = string.Empty;
        }

        IReadOnlyList<string> arguments = values.Texts(CommandParameterNames.Arguments);

        string? workingPath = values.Text(CommandParameterNames.WorkingPath);

        int? timeout = values.GetInt32(CommandParameterNames.TimeoutSeconds);
        if (timeout is <= 0)
        {
            fail("TimeoutSeconds 必须是正整数。");

            timeout = null;
        }

        int? maxChars = values.GetInt32(CommandParameterNames.MaxChars);
        if (maxChars is < 0)
        {
            fail("MaxChars 不能是负数。");

            maxChars = null;
        }

        bool? failOnNonZeroExitCode = values.GetBoolean(CommandParameterNames.FailOnNonZeroExitCode);

        return new CommandExecutionParameters
        {
            Program = program,
            Arguments = arguments,
            WorkingPath = string.IsNullOrWhiteSpace(workingPath) ? null : workingPath,
            Variables = variables,
            RootDirectory = rootDirectory,
            TimeoutSeconds = timeout ?? CommandNodeTypes.DefaultTimeoutSeconds,
            MaxChars = maxChars ?? CommandNodeTypes.DefaultMaxChars,
            FailOnNonZeroExitCode = failOnNonZeroExitCode ?? false,
        };
    }
}

/// <summary>命令节点参数段的字段名。</summary>
internal static class CommandParameterNames
{
    /// <summary>程序字段。</summary>
    internal const string Program = "Program";

    /// <summary>参数数组字段。</summary>
    internal const string Arguments = "Arguments";

    /// <summary>工作路径字段。</summary>
    internal const string WorkingPath = "WorkingPath";

    /// <summary>命令变量映射字段。</summary>
    internal const string Variables = "Variables";

    /// <summary>等待上限秒数字段。</summary>
    internal const string TimeoutSeconds = "TimeoutSeconds";

    /// <summary>输出字符上限字段。</summary>
    internal const string MaxChars = "MaxChars";

    /// <summary>退出码非零是否阻塞的字段。</summary>
    internal const string FailOnNonZeroExitCode = "FailOnNonZeroExitCode";
}