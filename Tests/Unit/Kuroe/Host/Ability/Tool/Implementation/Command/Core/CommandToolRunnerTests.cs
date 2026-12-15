using System.Text.Json;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;
using Kuroe.Host.Ability.Tool.Implementation.Command.Contract;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Process;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.Command.Tests;

/// <summary>命令执行编排：进程由替身给出结果，全程不起进程。</summary>
public sealed class CommandToolRunnerTests
{
    /// <summary>路径实参：两个目录与一个以 - 开头的文件名。</summary>
    private static readonly string[] PathList = ["src/a", "docs/b", "-a.txt"];

    [Fact(DisplayName = "执行返回合并输出与命令和退出码")]
    public void ExecuteReturnsMergedOutputWithCommandAndExitCode()
    {
        FakeProcessRunner process = new()
        {
            Result = new ProcessResult($"一{Environment.NewLine}二{Environment.NewLine}", 0, false),
        };

        string root = Root();
        ErrorOr<ToolPayload> result = Invoke(Definition(), root, Given(), process);

        Assert.False(result.IsError);
        JsonElement invocation = result.Value.Data.GetProperty("invocation");
        Assert.Equal("cmd", invocation.GetProperty("program").GetString());
        Assert.Empty(invocation.GetProperty("arguments").EnumerateArray());
        Assert.Equal(root, invocation.GetProperty("workingDirectory").GetString());
        Assert.Equal($"一{Environment.NewLine}二", result.Value.Data.GetProperty("output").GetString());
        Assert.Equal(0, result.Value.Data.GetProperty("exitCode").GetInt32());
        Assert.False(result.Value.Data.GetProperty("truncated").GetBoolean());
    }

    [Theory]
    [InlineData("一 二", "\"一 二\"", Label = "含空格")]
    [InlineData("一\"二", "\"一\"\"二\"", Label = "含引号")]
    [InlineData("", "\"\"", Label = "空字符串")]
    public void ExecuteQuotesArgumentsThatNeedItInTheErrorMessage(string value, string expected)
    {
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [CommandToolParameter.Text(new ToolName("text"), "文本")],
            [new("cmd", null), new("echo", null), new("{text}", null)],
            null,
            5,
            200);
        FakeProcessRunner process = new()
        {
            Failure = new ProcessStartException("无法启动 cmd。"),
        };

        ErrorOr<ToolPayload> result = Invoke(definition, Root(), Given(("text", value)), process);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Execute, result.FirstError.Code);
        Assert.Equal($"命令：cmd echo {expected}\n无法启动 cmd。", result.FirstError.Description);
    }

    [Fact(DisplayName = "执行按定义上限截断输出")]
    public void ExecuteTruncatesOutputAtDefinitionLimit()
    {
        FakeProcessRunner process = new()
        {
            Result = new ProcessResult("abcdefgh", 1, false),
        };

        ErrorOr<ToolPayload> result = Invoke(Definition(outputLimit: 5), Root(), Given(), process);

        Assert.False(result.IsError);
        Assert.Equal("cmd", result.Value.Data.GetProperty("invocation").GetProperty("program").GetString());
        Assert.Equal("abcde", result.Value.Data.GetProperty("output").GetString());
        Assert.Equal(1, result.Value.Data.GetProperty("exitCode").GetInt32());
        Assert.True(result.Value.Data.GetProperty("truncated").GetBoolean());
    }

    [Fact(DisplayName = "执行报告空输出与退出码")]
    public void ExecuteReportsEmptyOutputWithExitCode()
    {
        FakeProcessRunner process = new()
        {
            Result = new ProcessResult(string.Empty, 3, false),
        };

        ErrorOr<ToolPayload> result = Invoke(Definition(), Root(), Given(), process);

        Assert.False(result.IsError);
        Assert.Equal("cmd", result.Value.Data.GetProperty("invocation").GetProperty("program").GetString());
        Assert.Equal(string.Empty, result.Value.Data.GetProperty("output").GetString());
        Assert.Equal(3, result.Value.Data.GetProperty("exitCode").GetInt32());
    }

    [Fact(DisplayName = "命令返回 schema 描述调用对象")]
    public void ReturnSchemaDescribesTheInvocationObject()
    {
        JsonElement data = Definition().Definition.ReturnSchema.Json
            .GetProperty("anyOf")
            .EnumerateArray()
            .First()
            .GetProperty("properties")
            .GetProperty("data");
        JsonElement invocation = data.GetProperty("properties").GetProperty("invocation");

        Assert.Equal("object", invocation.GetProperty("type").GetString());
        Assert.True(invocation.GetProperty("properties").TryGetProperty("program", out _));
        Assert.True(invocation.GetProperty("properties").TryGetProperty("arguments", out _));
        Assert.True(invocation.GetProperty("properties").TryGetProperty("workingDirectory", out _));
    }

    [Fact(DisplayName = "执行把超时报告为失败")]
    public void ExecuteReportsTimeoutAsFailure()
    {
        FakeProcessRunner process = new()
        {
            Result = new ProcessResult("部分输出", 0, true),
        };

        ErrorOr<ToolPayload> result = Invoke(Definition(timeoutSeconds: 5), Root(), Given(), process);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Execute, result.FirstError.Code);
        Assert.Equal("命令：cmd\n命令在 5 秒内未结束，已终止。", result.FirstError.Description);
    }

    [Fact(DisplayName = "执行传播进程失败")]
    public void ExecutePropagatesProcessFailure()
    {
        FakeProcessRunner process = new()
        {
            Failure = new ProcessStartException("无法启动 cmd。"),
        };

        ErrorOr<ToolPayload> result = Invoke(Definition(), Root(), Given(), process);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Execute, result.FirstError.Code);
        Assert.Equal("命令：cmd\n无法启动 cmd。", result.FirstError.Description);
    }

    [Fact(DisplayName = "执行传递展开实参工作目录与超时")]
    public void ExecutePassesExpandedArgumentsWorkingDirectoryAndTimeout()
    {
        string root = Root();
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [],
            [new("cmd", null), new("echo", null), new("一", null)],
            "src",
            7,
            200);
        FakeProcessRunner process = new();

        ErrorOr<ToolPayload> result = Invoke(definition, root, Given(), process);

        Assert.False(result.IsError);
        Assert.Equal("cmd", process.Program);
        Assert.Equal(["echo", "一"], process.Arguments);
        Assert.Equal(Path.GetFullPath("src", root), process.WorkingDirectory);
        Assert.Equal(TimeSpan.FromSeconds(7), process.Timeout);
    }

    [Fact(DisplayName = "执行把超时限制到最大值")]
    public void ExecuteClampsTimeoutToMaximum()
    {
        FakeProcessRunner process = new();

        ErrorOr<ToolPayload> result = Invoke(Definition(timeoutSeconds: int.MaxValue), Root(), Given(), process);

        Assert.False(result.IsError);
        Assert.Equal(TimeSpan.FromSeconds(CommandToolTemplate.MaxTimeoutSeconds), process.Timeout);
    }

    [Fact(DisplayName = "执行把路径参数展开为绝对路径")]
    public void ExecuteExpandsPathParametersAsAbsolutePaths()
    {
        string root = Root();
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [CommandToolParameter.PathList(new ToolName("paths"), "路径")],
            [new("cmd", null), new("--", null), new("{paths}", null)],
            null,
            5,
            200);
        FakeProcessRunner process = new();

        ErrorOr<ToolPayload> result = Invoke(definition, root, Given(("paths", PathList)), process);

        Assert.False(result.IsError);
        Assert.Equal(
            [
                "--",
                Path.GetFullPath("src/a", root),
                Path.GetFullPath("docs/b", root),
                Path.GetFullPath("-a.txt", root),
            ],
            process.Arguments);
    }

    [Fact(DisplayName = "执行把标量路径参数展开为绝对路径")]
    public void ExecuteExpandsScalarPathParameterAsAbsolutePath()
    {
        string root = Root();
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [CommandToolParameter.Path(new ToolName("path"), "路径")],
            [new("cmd", null), new("{path}", null)],
            null,
            5,
            200);
        FakeProcessRunner process = new();

        ErrorOr<ToolPayload> result = Invoke(definition, root, Given(("path", "-a.txt")), process);

        Assert.False(result.IsError);
        Assert.Equal([Path.GetFullPath("-a.txt", root)], process.Arguments);
    }

    [Fact(DisplayName = "执行按布尔开关包含或省略固定文本项")]
    public void ExecuteIncludesOrOmitsAFixedItemByFlag()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [CommandToolParameter.Flag(new ToolName("staged"), "开关", defaultFlag: false)],
            [new("cmd", null), new("--staged", CommandToolFlagCondition.IsTrue(new ToolName("staged")))],
            null,
            5,
            200);
        FakeProcessRunner included = new();
        FakeProcessRunner omitted = new();

        ErrorOr<ToolPayload> on = Invoke(definition, Root(), Given(("staged", true)), included);
        ErrorOr<ToolPayload> off = Invoke(definition, Root(), Given(("staged", false)), omitted);

        Assert.False(on.IsError);
        Assert.Equal(["--staged"], included.Arguments);
        Assert.False(off.IsError);
        Assert.Empty(omitted.Arguments);
    }

    [Fact(DisplayName = "执行在启动进程前拒绝工作目录之外的路径")]
    public void ExecuteRejectsPathOutsideWorkingDirectoryBeforeStartingProcess()
    {
        CommandToolDefinition definition = PathDefinition(CommandToolParameter.Path(new ToolName("path"), "路径"));
        FakeProcessRunner process = new();

        ErrorOr<ToolPayload> result = Invoke(
            definition,
            Root(),
            Given(("path", Path.Combine("..", "escape.txt"))),
            process);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Path, result.FirstError.Code);
        Assert.Contains("不在工作路径内", result.FirstError.Description, StringComparison.Ordinal);
        Assert.False(process.Called);
    }

    [Fact(DisplayName = "执行拒绝工作路径越出工作区")]
    public void ExecuteRejectsAWorkingPathOutsideTheWorkspace()
    {
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [],
            [new("cmd", null)],
            "../escape",
            5,
            200);
        FakeProcessRunner process = new();

        ErrorOr<ToolPayload> result = Invoke(definition, Root(), Given(), process);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Path, result.FirstError.Code);
        Assert.Contains(
            "工作路径 ../escape 不是工作区内的合法路径",
            result.FirstError.Description,
            StringComparison.Ordinal);
        Assert.False(process.Called);
    }

    [Fact(DisplayName = "执行按工作路径解析准入规则")]
    public void ExecuteAppliesAccessRulesRelativeToTheWorkingPath()
    {
        string root = Root();
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [CommandToolParameter.Path(new ToolName("path"), "路径", pathAccess: new ToolFilePathAccess(["src"], []))],
            [new("cmd", null), new("{path}", null)],
            "sub",
            5,
            200);
        FakeProcessRunner allowed = new();

        ErrorOr<ToolPayload> result = Invoke(definition, root, Given(("path", "src/a.txt")), allowed);

        Assert.False(result.IsError);
        Assert.Equal([Path.GetFullPath(Path.Combine("sub", "src", "a.txt"), root)], allowed.Arguments);

        FakeProcessRunner denied = new();
        ErrorOr<ToolPayload> blocked = Invoke(definition, root, Given(("path", "docs/b.txt")), denied);

        Assert.True(blocked.IsError);
        Assert.Equal(ToolErrorCodes.Path, blocked.FirstError.Code);
        Assert.Contains("白名单", blocked.FirstError.Description, StringComparison.Ordinal);
        Assert.False(denied.Called);
    }

    [Fact(DisplayName = "执行在启动进程前拒绝超出允许范围的路径列表项")]
    public void ExecuteRejectsPathListItemOutsideAllowBeforeStartingProcess()
    {
        CommandToolDefinition definition = PathDefinition(
            CommandToolParameter.PathList(new ToolName("path"), "路径", pathAccess: new ToolFilePathAccess(["src"], [])));
        FakeProcessRunner process = new();

        ErrorOr<ToolPayload> result = Invoke(
            definition,
            Root(),
            Given(("path", PathList)),
            process);

        Assert.True(result.IsError);
        Assert.Equal(ToolErrorCodes.Path, result.FirstError.Code);
        Assert.Contains("docs/b", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("白名单", result.FirstError.Description, StringComparison.Ordinal);
        Assert.False(process.Called);
    }

    [Fact(DisplayName = "执行从根变量解析声明工作路径")]
    public void ExecuteResolvesTheDeclaredWorkingPathFromTheRootVariable()
    {
        string root = Root();
        CommandToolDefinition definition = new(
            new ToolPath("Execution"),
            "说明",
            [],
            [new("cmd", null)],
            "src",
            5,
            200,
            ["root"]);
        ToolBinding binding = new(
            new FixedPortAccess(new ExecutionPortName("root"), root),
            new Dictionary<string, ExecutionPortName>
            {
                ["root"] = new ExecutionPortName("root"),
            });
        FakeProcessRunner process = new();

        ErrorOr<ToolPayload> result = new CommandTool(definition, binding, root, process)
            .Function
            .Invoke(new ToolCallArguments(Given()));

        Assert.False(result.IsError);
        Assert.Equal(Path.GetFullPath("src", root), process.WorkingDirectory);
    }

    /// <summary>临时测试根目录，路径不需要实际存在。</summary>
    private static string Root() => Path.Combine(Path.GetTempPath(), "kuroe-tests", "command-tool-runner-tests");

    /// <summary>测试用的命令定义，程序固定，超时与输出上限可调。</summary>
    private static CommandToolDefinition Definition(int timeoutSeconds = 5, int outputLimit = 200) =>
        new(
            new ToolPath("Execution"),
            "说明",
            [],
            [new("cmd", null)],
            null,
            timeoutSeconds,
            outputLimit);

    /// <summary>带路径参数的命令定义，路径校验在启动进程前完成。</summary>
    private static CommandToolDefinition PathDefinition(CommandToolParameter parameter) =>
        new(
            new ToolPath("Execution"),
            "说明",
            [parameter],
            [new("cmd", null), new("{path}", null)],
            null,
            5,
            200);

    /// <summary>通过工具函数调用，进程由替身执行。</summary>
    private static ErrorOr<ToolPayload> Invoke(
        CommandToolDefinition definition,
        string root,
        Dictionary<string, object?> values,
        IProcessRunner process) =>
        new CommandTool(definition, root, process).Function.Invoke(new ToolCallArguments(values));

    /// <summary>一次调用的实参。</summary>
    private static Dictionary<string, object?> Given(params (string Name, object? Value)[] values) =>
        values.ToDictionary(value => value.Name, value => value.Value);

    /// <summary>记录调用并返回预设结果或错误的进程替身。</summary>
    private sealed class FakeProcessRunner : IProcessRunner
    {
        public ProcessResult Result { get; init; } = new(string.Empty, 0, false);

        public ProcessStartException? Failure { get; init; }

        public bool Called { get; private set; }

        public string? Program { get; private set; }

        public IReadOnlyList<string> Arguments { get; private set; } = [];

        public string? WorkingDirectory { get; private set; }

        public TimeSpan Timeout { get; private set; }

        public ProcessResult Run(
            string program,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            TimeSpan timeout)
        {
            Called = true;
            Program = program;
            Arguments = arguments;
            WorkingDirectory = workingDirectory;
            Timeout = timeout;

            if (Failure is { } failure)
            {
                throw failure;
            }

            return Result;
        }
    }

    /// <summary>固定返回一个端口文本的访问。</summary>
    private sealed class FixedPortAccess(ExecutionPortName fixedPort, string text) : IExecutionPortAccess
    {
        public IReadOnlyList<ExecutionOutputPort> Outputs => [];

        public string? Text(ExecutionPortName port) => port == fixedPort ? text : null;
    }
}
