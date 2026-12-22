using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;
using Kuroe.Host.Platform;
using Process;

namespace Kuroe.Host.Ability.Tool.Implementation.Command;

/// <summary>命令的执行编排：读取路径变量，展开模板，经进程端口启动命令，把输出文本交回模型。
/// 路径参数由工具函数在调用前校验，这里按同一规则取出解析后的绝对路径供模板展开。</summary>
internal sealed class CommandToolRunner
{
    private readonly CommandToolDefinition _definition;
    private readonly IProcessRunner _process;
    private readonly IReadOnlyDictionary<string, string> _variables;
    private readonly Error? _bindingError;
    private readonly ResolvedPath _workingDirectory;

    /// <summary>用定义、变量读取、工作区根与进程执行建立编排。</summary>
    public CommandToolRunner(
        CommandToolDefinition definition,
        Func<string, string?> variableText,
        string workspaceRoot,
        IProcessRunner process)
    {
        _definition = definition;
        _process = process;

        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspaceRoot,
            variableText,
            definition.WorkingPath,
            definition.PathVariables);
        _variables = resolved.IsError
            ? []
            : resolved.Value.Variables.ToDictionary(pair => pair.Key, pair => pair.Value.Value);
        _workingDirectory = resolved.IsError
            ? WorkspacePath.Absolute(workspaceRoot)
            : resolved.Value.Path;
        _bindingError = resolved.IsError ? ToolErrors.Path(resolved.FirstError.Description) : null;

        PathScope = new ToolFilePathScope(_workingDirectory, _workingDirectory, "工作路径");
    }

    /// <summary>路径参数的解析范围：实参按工作路径解析，根目录也是工作路径。</summary>
    public ToolFilePathScope PathScope { get; }

    /// <summary>展开模板并执行命令，结果交回结构化输出，错误以 ErrorOr 表达。路径参数由命令工具自行解析后以绝对路径进入命令行。</summary>
    public ErrorOr<ToolPayload> Execute(CommandToolInput arguments)
    {
        if (_bindingError is { } error)
        {
            return error;
        }

        ErrorOr<IReadOnlyDictionary<ToolName, object?>> resolved = ResolvePaths(arguments);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        ErrorOr<IReadOnlyList<string>> argv = _definition.CommandLine(arguments.Replace(resolved.Value), _variables);
        if (argv.IsError)
        {
            return argv.ErrorsOrEmptyList;
        }

        return Invoke(argv.Value);
    }

    /// <summary>解析全部路径参数，返回按参数名给出的替换值，未给出的参数不出现在结果里。</summary>
    private ErrorOr<IReadOnlyDictionary<ToolName, object?>> ResolvePaths(CommandToolInput arguments)
    {
        Dictionary<ToolName, object?> resolved = [];

        foreach (CommandToolParameter parameter in _definition.Parameters.Where(parameter => parameter.IsPath))
        {
            IReadOnlyList<string> values = parameter.Values(arguments);
            if (values.Count == 0)
            {
                continue;
            }

            List<string> absolute = [];
            foreach (string value in values)
            {
                ErrorOr<PathArgument> argument = PathArgument.Create(value, parameter.Name.Value);
                if (argument.IsError)
                {
                    return ToolErrors.Argument(argument.FirstError.Description);
                }

                ErrorOr<ResolvedPath> path = PathScope.Resolve(argument.Value, parameter.PathAccess);
                if (path.IsError)
                {
                    return path.ErrorsOrEmptyList;
                }

                absolute.Add(path.Value.Value);
            }

            resolved[parameter.Name] = parameter.IsList ? absolute : absolute[0];
        }

        return resolved;
    }

    /// <summary>在工作目录执行展开后的命令行，交回命令行、退出码、输出与截断标记；超时或启动失败以 ErrorOr 表达。</summary>
    private ErrorOr<ToolPayload> Invoke(IReadOnlyList<string> argv)
    {
        string command = $"命令：{CommandText(argv)}";

        ProcessResult result;
        try
        {
            result = _process.Run(
                argv[0],
                [.. argv.Skip(1)],
                _workingDirectory.Value,
                Timeout());
        }
        catch (ProcessStartException ex)
        {
            return ExecuteError(command, ex.Message);
        }

        if (result.TimedOut)
        {
            return ExecuteError(command, $"命令在 {_definition.TimeoutSeconds} 秒内未结束，已终止。");
        }

        string text = result.Output.TrimEnd();
        bool truncated = text.Length > _definition.OutputLimit;
        string output = truncated ? text[.._definition.OutputLimit] : text;
        CommandInvocationData invocation = new(
            argv[0],
            [.. argv.Skip(1)],
            _workingDirectory.Value);

        return ToolDataJson.Payload(
            new CommandToolData(invocation, result.ExitCode, output, truncated),
            CommandToolJson.Default.CommandToolData);
    }

    /// <summary>执行失败的文本以命令行开头，后接失败原因。</summary>
    private static Error ExecuteError(string command, string message) =>
        ToolErrors.Execute($"{command}\n{message}");

    /// <summary>命令行展示文本：程序与实参逐个拼接，空实参或含空白、双引号的实参加双引号，内部双引号写两个。</summary>
    private static string CommandText(IReadOnlyList<string> argv) =>
        string.Join(" ", argv.Select(CommandArgument));

    /// <summary>一个实参的展示文本。</summary>
    private static string CommandArgument(string argument) =>
        argument.Length == 0 || argument.Any(char.IsWhiteSpace) || argument.Contains('"')
            ? $"\"{argument.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : argument;

    /// <summary>等待上限，按定义收窄到毫秒换算不溢出的范围。</summary>
    private TimeSpan Timeout() =>
        TimeSpan.FromSeconds(Math.Min(_definition.TimeoutSeconds, CommandToolTemplate.MaxTimeoutSeconds));
}
