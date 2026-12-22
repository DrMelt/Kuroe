using ErrorOr;
using Process;
using Xunit;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.TestSupport;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Command.Tests;

/// <summary>命令执行器：按命令变量执行进程，成功交回合并输出，失败交回原因。</summary>
public sealed class CommandExecutionRunnerTests
{
    private static readonly string Root = FixedTestRoot.Of("command-execution-runner-tests");

    [Fact(DisplayName = "执行返回去空白输出")]
    public async Task ExecuteReturnsTheTrimmedOutput()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns($"一{Environment.NewLine}二{Environment.NewLine}");
        CommandExecutionParameters parameters = Parameters();
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal(ExecutionOutputKind.Content, result.Value.Kind);
        Assert.Equal($"一{Environment.NewLine}二", result.Value.Content);
    }

    [Fact(DisplayName = "非零退出码默认视为成功")]
    public async Task NonZeroExitCodeSucceedsByDefault()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("错误", exitCode: 2);
        CommandExecutionParameters parameters = Parameters();
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal("错误", result.Value.Content);
    }

    [Fact(DisplayName = "声明时非零退出码视为失败")]
    public async Task NonZeroExitCodeFailsWhenDeclared()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("错误", exitCode: 2);
        CommandExecutionParameters parameters = Parameters(failOnNonZeroExitCode: true);
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        result.AssertErrorCode(CommandErrorCodes.Failed);
        Assert.Contains("退出码 2", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("错误", result.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "执行交回可解码的成功报告")]
    public async Task ExecutePublishesADecodableSuccessReport()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("输出");
        CommandExecutionRunner runner = Runner(Parameters(), process);

        Assert.False((await runner.ExecuteAsync(CancellationToken.None)).IsError);

        ExecutionPayload report = runner.Data.Find(CommandExecutionReports.Format)!;
        Assert.Equal(CommandExecutionReports.Executor, runner.Executor);
        Assert.False(string.IsNullOrWhiteSpace(report.Format));

        CommandExecutionReportPayload payload = CommandReportCodec.Decode(report);
        Assert.Equal(ExecutionReportPhase.Succeeded, payload.Phase);
        Assert.Equal("dotnet", payload.Program);
        Assert.Equal(["--version"], payload.Arguments);
        Assert.Equal(Root, payload.WorkingDirectory);
        Assert.Equal(5, payload.TimeoutSeconds);
        Assert.False(payload.TimedOut);
        Assert.Equal(0, payload.ExitCode);
        Assert.NotNull(payload.Elapsed);
        Assert.Equal("输出".Length, payload.OutputChars);
        Assert.Null(payload.Detail);
    }

    [Fact(DisplayName = "超时报告记下超时与耗时")]
    public async Task ATimeoutReportRecordsTheTimeoutAndTheElapsedTime()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("部分输出", timedOut: true);
        CommandExecutionRunner runner = Runner(Parameters(), process);

        (await runner.ExecuteAsync(CancellationToken.None)).AssertErrorCode(CommandErrorCodes.Failed);

        CommandExecutionReportPayload payload = CommandReportCodec.Decode(runner.Data.Find(CommandExecutionReports.Format)!);
        Assert.Equal(ExecutionReportPhase.Failed, payload.Phase);
        Assert.True(payload.TimedOut);
        Assert.Equal(5, payload.TimeoutSeconds);
        Assert.NotNull(payload.Elapsed);
        Assert.NotNull(payload.Detail);
    }

    [Fact(DisplayName = "启动失败的报告保留参数与目录")]
    public async Task AStartFailureReportKeepsTheArgumentsAndTheDirectory()
    {
        FakeProcessRunner process = new FakeProcessRunner().Throws("无法启动 dotnet。");
        CommandExecutionRunner runner = Runner(Parameters(), process);

        (await runner.ExecuteAsync(CancellationToken.None)).AssertErrorCode(CommandErrorCodes.Failed);

        CommandExecutionReportPayload payload = CommandReportCodec.Decode(runner.Data.Find(CommandExecutionReports.Format)!);
        Assert.Equal(ExecutionReportPhase.Failed, payload.Phase);
        Assert.Equal(["--version"], payload.Arguments);
        Assert.Equal(Root, payload.WorkingDirectory);
        Assert.Null(payload.Elapsed);
        Assert.Null(payload.ExitCode);
    }

    [Fact(DisplayName = "失败交回可解码的失败报告")]
    public async Task AFailurePublishesADecodableFailureReport()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("错误", exitCode: 2);
        CommandExecutionRunner runner = Runner(Parameters(failOnNonZeroExitCode: true), process);

        (await runner.ExecuteAsync(CancellationToken.None)).AssertErrorCode(CommandErrorCodes.Failed);

        CommandExecutionReportPayload payload = CommandReportCodec.Decode(runner.Data.Find(CommandExecutionReports.Format)!);
        Assert.Equal(ExecutionReportPhase.Failed, payload.Phase);
        Assert.Equal(2, payload.ExitCode);
        Assert.False(payload.TimedOut);
        Assert.Equal("错误".Length, payload.OutputChars);
        Assert.NotNull(payload.Detail);
    }

    [Fact(DisplayName = "空输出以空内容成功")]
    public async Task EmptyOutputSucceedsWithEmptyContent()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns(string.Empty, exitCode: 1);
        CommandExecutionParameters parameters = Parameters();
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal(string.Empty, result.Value.Content);
    }

    [Fact(DisplayName = "超时视为失败")]
    public async Task TimeoutFails()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("部分输出", timedOut: true);
        CommandExecutionParameters parameters = Parameters();
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        result.AssertErrorCode(CommandErrorCodes.Failed);
        Assert.Equal("命令在 5 秒内未结束，已终止。", result.FirstError.Description);
    }

    [Fact(DisplayName = "取消交回可解码的中断报告")]
    public async Task CancellationPublishesADecodableInterruptedReport()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("不会执行");
        CommandExecutionRunner runner = Runner(Parameters(), process);
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.ExecuteAsync(cancellation.Token));

        CommandExecutionReportPayload payload = CommandReportCodec.Decode(runner.Data.Find(CommandExecutionReports.Format)!);
        Assert.Equal(ExecutionReportPhase.Interrupted, payload.Phase);
        Assert.NotNull(payload.Detail);
        Assert.Equal(0, process.Calls);
    }

    [Fact(DisplayName = "启动失败视为失败")]
    public async Task StartFailureFails()
    {
        FakeProcessRunner process = new FakeProcessRunner().Throws("无法启动 dotnet。");
        CommandExecutionParameters parameters = Parameters();
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        result.AssertErrorCode(CommandErrorCodes.Failed);
        Assert.Equal("无法启动 dotnet。", result.FirstError.Description);
    }

    [Fact(DisplayName = "执行传递程序实参目录与超时")]
    public async Task ExecutePassesProgramArgumentsDirectoryAndTimeout()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters();
        CommandExecutionRunner runner = Runner(parameters, process);

        await runner.ExecuteAsync(CancellationToken.None);

        Assert.Equal("dotnet", process.Program);
        Assert.Equal(["--version"], process.Arguments);
        Assert.Equal(Root, process.WorkingDirectory);
        Assert.Equal(TimeSpan.FromSeconds(5), process.Timeout);
    }

    [Fact(DisplayName = "实参展开变量但不校验路径")]
    public async Task ArgumentsExpandVariablesWithoutPathValidation()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters(
            arguments: ["clone", "--branch", "{分支名}", "{仓库地址}", "."],
            variables: new Dictionary<string, string>
            {
                ["root"] = "任务路径",
                ["仓库地址"] = "仓库地址",
                ["分支名"] = "分支名",
            });
        CommandExecutionRunner runner = Runner(
            parameters,
            process,
            Input(
                ("任务路径", Root),
                ("仓库地址", @"D:\outside\repo.git"),
                ("分支名", "feature/x")));

        await runner.ExecuteAsync(CancellationToken.None);

        Assert.Equal(["clone", "--branch", "feature/x", @"D:\outside\repo.git", "."], process.Arguments);
        Assert.Equal(Root, process.WorkingDirectory);
    }

    [Fact(DisplayName = "未映射的实参占位符在启动前失败")]
    public async Task UnmappedArgumentPlaceholderFailsWithoutStarting()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters(arguments: ["clone", "{missing}"]);
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        result.AssertErrorCode(CommandErrorCodes.Failed);
        Assert.Contains("含未映射的变量 missing", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Equal(0, process.Calls);
    }

    [Fact(DisplayName = "执行把根变量作为默认目录")]
    public async Task ExecuteUsesTheRootVariableAsTheDefaultDirectory()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters();
        CommandExecutionRunner runner = Runner(
            parameters,
            process,
            Input(("任务路径", Path.Combine(Root, "sub"))));

        await runner.ExecuteAsync(CancellationToken.None);

        Assert.Equal(Path.Combine(Root, "sub"), process.WorkingDirectory);
    }

    [Fact(DisplayName = "执行从根变量解析声明目录")]
    public async Task ExecuteResolvesTheDeclaredDirectoryFromTheRootVariable()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters(directory: "sub");
        CommandExecutionRunner runner = Runner(parameters, process, Input(("任务路径", Root)));

        await runner.ExecuteAsync(CancellationToken.None);

        Assert.Equal(Path.Combine(Root, "sub"), process.WorkingDirectory);
    }

    [Fact(DisplayName = "工作区之外的目录失败")]
    public async Task DirectoryOutsideTheWorkspaceFails()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters(directory: "../escape");
        CommandExecutionRunner runner = Runner(parameters, process, Input(("任务路径", Root)));

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        result.AssertErrorCode(CommandErrorCodes.Failed);
        Assert.Contains(
            "WorkingPath {root}/../escape 不是工作区内的合法路径",
            result.FirstError.Description,
            StringComparison.Ordinal);
        Assert.Equal(0, process.Calls);
    }

    [Fact(DisplayName = "展开目录前解析相对根")]
    public async Task RelativeRootIsResolvedBeforeExpandingTheDirectory()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters(directoryTemplate: "{root}");
        CommandExecutionRunner runner = Runner(parameters, process, Input(("任务路径", "sub")));

        await runner.ExecuteAsync(CancellationToken.None);

        Assert.Equal(Path.Combine(Root, "sub"), process.WorkingDirectory);
    }

    [Fact(DisplayName = "相对根是目录模板的基准")]
    public async Task RelativeRootIsTheBaseOfTheDirectoryTemplate()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters(directoryTemplate: "{root}/src");
        CommandExecutionRunner runner = Runner(parameters, process, Input(("任务路径", "sub")));

        await runner.ExecuteAsync(CancellationToken.None);

        Assert.Equal(Path.Combine(Root, "sub", "src"), process.WorkingDirectory);
    }

    [Fact(DisplayName = "目录变量相对根解析")]
    public async Task DirectoryVariablesAreRelativeToTheRoot()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters(
            directoryTemplate: "{root}/{sub}",
            variables: new Dictionary<string, string>
            {
                ["root"] = "任务路径",
                ["sub"] = "子目录",
            });
        CommandExecutionRunner runner = Runner(
            parameters,
            process,
            Input(("任务路径", "task"), ("子目录", "src")));

        await runner.ExecuteAsync(CancellationToken.None);

        Assert.Equal(Path.Combine(Root, "task", "src"), process.WorkingDirectory);
    }

    [Fact(DisplayName = "命令执行变量根在工作区之外失败")]
    public async Task VariableRootOutsideTheWorkspaceFails()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("ok");
        CommandExecutionParameters parameters = Parameters();
        CommandExecutionRunner runner = Runner(
            parameters,
            process,
            Input(("任务路径", Path.GetFullPath("..", Root))));

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        result.AssertErrorCode(CommandErrorCodes.Failed);
        Assert.Contains("不是工作区内的合法路径", result.FirstError.Description, StringComparison.Ordinal);
        Assert.Equal(0, process.Calls);
    }

    [Fact(DisplayName = "输出按声明上限截断")]
    public async Task OutputIsTruncatedAtTheDeclaredLimit()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("abcdef");
        CommandExecutionParameters parameters = Parameters(maxChars: 3);
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal("abc", result.Value.Content);
        Assert.True(CommandReportCodec.Decode(runner.Data.Find(CommandExecutionReports.Format)!).Truncated);
    }

    [Fact(DisplayName = "失败说明的输出按同一上限截断并附截断提示")]
    public async Task FailureDetailTruncatesAtTheDeclaredLimit()
    {
        FakeProcessRunner process = new FakeProcessRunner().Returns("abcdef", exitCode: 2);
        CommandExecutionParameters parameters = Parameters(maxChars: 3, failOnNonZeroExitCode: true);
        CommandExecutionRunner runner = Runner(parameters, process);

        ErrorOr<ExecutionOutput> result = await runner.ExecuteAsync(CancellationToken.None);

        result.AssertErrorCode(CommandErrorCodes.Failed);
        Assert.Equal("命令退出码 2：abc…输出已截断", result.FirstError.Description);
        CommandExecutionReportPayload payload = CommandReportCodec.Decode(runner.Data.Find(CommandExecutionReports.Format)!);
        Assert.Equal(3, payload.OutputChars);
        Assert.True(payload.Truncated);
    }

    private static CommandExecutionRunner Runner(
        CommandExecutionParameters parameters,
        FakeProcessRunner process,
        ExecutionRequest? request = null) =>
        new(parameters, process, new Entry(request ?? Input()), TestTime.Clock());

    private static ExecutionRequest Input(
        params (string Port, string Text)[] texts)
    {
        Dictionary<ExecutionPortName, string> values = new() { [new ExecutionPortName("任务路径")] = Root };
        foreach ((string port, string text) in texts)
        {
            values[new ExecutionPortName(port)] = text;
        }

        return new ExecutionRequest(
            new ExecutionOwnerId("1"),
            new ExecutionStepId("整体/节点"),
            CommandExecutionReports.Executor,
            [],
            [.. values.Select(pair => new ExecutionInputValue(pair.Key, pair.Value, null))],
            []);
    }

    private static CommandExecutionParameters Parameters(
        int maxChars = 8000,
        string? directory = null,
        bool failOnNonZeroExitCode = false,
        IReadOnlyList<string>? arguments = null,
        IReadOnlyDictionary<string, string>? variables = null,
        string? directoryTemplate = null) => new()
        {
            Program = "dotnet",
            Arguments = arguments ?? ["--version"],
            WorkingPath = directoryTemplate ?? (directory is null ? null : $"{{root}}/{directory}"),
            Variables = variables ?? new Dictionary<string, string> { ["root"] = "任务路径" },
            RootDirectory = Root,
            TimeoutSeconds = 5,
            MaxChars = maxChars,
            FailOnNonZeroExitCode = failOnNonZeroExitCode,
        };

    private sealed class Entry(ExecutionRequest request) : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        public ExecutionRequest Request => request;

        public ExecutionStatus ReadStatus() => throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            throw new NotSupportedException();

        public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendContent(string format, string label, string delta)
        {
        }

        public void ReportProgress(string text)
        {
        }
    }

    /// <summary>按入队顺序给出进程结果的替身。</summary>
    private sealed class FakeProcessRunner : IProcessRunner
    {
        private readonly Queue<Func<ProcessResult>> _results = new();

        public int Calls { get; private set; }

        public string? Program { get; private set; }

        public IReadOnlyList<string> Arguments { get; private set; } = [];

        public string? WorkingDirectory { get; private set; }

        public TimeSpan Timeout { get; private set; }

        public FakeProcessRunner Returns(string output, int exitCode = 0, bool timedOut = false)
        {
            _results.Enqueue(() => new ProcessResult(output, exitCode, timedOut));

            return this;
        }

        public FakeProcessRunner Throws(string message)
        {
            _results.Enqueue(() => throw new ProcessStartException(message));

            return this;
        }

        public ProcessResult Run(
            string program,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            TimeSpan timeout)
        {
            Calls++;
            Program = program;
            Arguments = arguments;
            WorkingDirectory = workingDirectory;
            Timeout = timeout;

            return _results.Count > 0
                ? _results.Dequeue()()
                : throw new InvalidOperationException("测试未给出进程结果。");
        }

        public Task<ProcessResult> RunAsync(
            string program,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(Run(program, arguments, workingDirectory, timeout));
        }
    }
}
