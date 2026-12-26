using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.TestSupport;
using Kuroe.Transport.Http.Server;
using Xunit;

namespace Kuroe.Server.Tests;

/// <summary>启动器：解析、装配、恢复、服务与收口的串接，以及各失败点的退出码与 stderr 输出。</summary>
public sealed class ServerLauncherTests
{
    private static readonly KuroeWorkspaceLayout Paths = KuroeWorkspaces.At(FixedTestRoot.Of("server-launcher-tests"));

    [Fact(DisplayName = "工作目录非法在装配前失败")]
    public async Task InvalidWorkDirectoryFailsBeforeAssembly()
    {
        using Harness harness = new()
        {
            ResolveDirectory = _ => [Error.Validation(FlowErrorCodes.WorkDirectoryInvalid, "工作目录不是合法路径。")],
        };

        int code = await harness.Launcher.RunAsync("坏\u0000路径", "http://127.0.0.1:1");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.False(harness.Assembled);
        Assert.False(harness.Served);
        Assert.Contains(FlowErrorCodes.WorkDirectoryInvalid, harness.Error.ToString(), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "装配被拒时写出告警与错误且不运行服务")]
    public async Task RejectedAssemblyReportsWarningsAndErrorsWithoutServing()
    {
        using Harness harness = new()
        {
            AssembleSession = _ => new KuroeSessionStartup.Rejected(
                [Error.Validation("Stub.FlowWarning", "某流程只有一个实现可用。")],
                [Error.Validation(FlowErrorCodes.FlowAssembly, "流程 默认 没有可用实现。")]),
        };

        int code = await harness.Launcher.RunAsync(null, "http://127.0.0.1:1");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.False(harness.Served);
        Assert.False(harness.Session.Disposed);
        Assert.Contains("某流程只有一个实现可用。", harness.Error.ToString(), StringComparison.Ordinal);
        Assert.Contains(FlowErrorCodes.FlowAssembly, harness.Error.ToString(), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "成功启动先恢复再运行服务，结束后收口并返回服务结果")]
    public async Task SuccessfulStartRestoresThenServesThenShutsDown()
    {
        using Harness harness = new()
        {
            ServeSession = (_, _, _, _, _) => Task.FromResult(7),
        };

        int code = await harness.Launcher.RunAsync("路径", "http://127.0.0.1:6000");

        Assert.Equal(7, code);
        Assert.Equal("路径", harness.Resolved);
        Assert.Equal(["serve", "session"], harness.Calls);
        Assert.True(harness.Session.Restored);
        Assert.True(harness.Session.Disposed);
        Assert.Equal("http://127.0.0.1:6000", harness.ServedUrl);
        Assert.Equal(Paths.ServerLogFile, harness.AssembledLogFile?.FilePath);
        Assert.Equal(Paths.ServerLogFile, harness.ServedLogFile?.FilePath);
        Assert.Same(harness.AssembledLogFile, harness.ServedLogFile);
    }

    [Fact(DisplayName = "启动告警送入服务以便握手告知客户端")]
    public async Task StartupWarningsArePassedToTheServer()
    {
        Error[] warnings = [Error.Validation("Stub.FlowWarning", "某流程只有一个实现可用。")];
        using Harness harness = new();
        harness.AssembleSession = _ => new KuroeSessionStartup.Started(warnings, harness.Session);

        await harness.Launcher.RunAsync(null, "http://127.0.0.1:1");

        Assert.Equal(warnings, harness.ServedWarnings);
    }

    [Fact(DisplayName = "恢复失败逐条报错但不阻断服务")]
    public async Task RecoveryFailuresAreReportedWithoutBlockingServe()
    {
        using Harness harness = new()
        {
            Report = new TaskLoadReport(
                [],
                [],
                [
                    new TaskLoadFailure(null, "a.json", [Error.Failure(FlowErrorCodes.RecordRead, "读取存档失败。")]),
                    new TaskLoadFailure(null, "b.json", [Error.Failure(FlowErrorCodes.RecordFormat, "存档格式不符。")]),
                ]),
        };

        int code = await harness.Launcher.RunAsync(null, "http://127.0.0.1:1");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Contains("读取存档失败。", harness.Error.ToString(), StringComparison.Ordinal);
        Assert.Contains("存档格式不符。", harness.Error.ToString(), StringComparison.Ordinal);
        Assert.True(harness.Served);
    }

    [Fact(DisplayName = "服务抛出的异常转为内部错误并完成收口")]
    public async Task ServeFailureStillShutsTheSessionDown()
    {
        using Harness harness = new()
        {
            ServeSession = (_, _, _, _, _) => throw new InvalidOperationException("服务故障"),
        };

        int code = await harness.Launcher.RunAsync(null, "http://127.0.0.1:1");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.True(harness.Session.Disposed);
        Assert.Contains(ServerErrorCodes.Internal, harness.Error.ToString(), StringComparison.Ordinal);
        Assert.Contains("服务故障", harness.Error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>启动器测试用的会话替身：恢复报告由用例给出，释放时记进调用序列。</summary>
    private sealed class StubSession(Func<TaskLoadReport> report, List<string> calls) : IKuroeSession
    {
        public bool Restored { get; private set; }

        public bool Disposed { get; private set; }

        public IPendingDelivery Delivery => throw new NotSupportedException();

        public ITaskActionPort Actions => throw new NotSupportedException();

        public IFlowTemplates Flows => throw new NotSupportedException();

        public IFlowLibraryPort Library => throw new NotSupportedException();

        public IAssistantSessions Assistant => throw new NotSupportedException();

        public ICatalogPort Catalog => throw new NotSupportedException();

        public ISettingsPort Settings => throw new NotSupportedException();

        public ITaskReader Tasks => throw new NotSupportedException();

        public IToolCatalog Tools => throw new NotSupportedException();

        public StartupSummary Summary => new("示例模型", 1, 1, 1, 1);

        public DateTimeOffset Now => DateTimeOffset.UnixEpoch;

        public event Action<ExecutionNotice>? Notified { add { } remove { } }

        public event Action<DialogueTurnArrival>? TurnCompleted { add { } remove { } }

        public event Action<TaskId>? TaskChanged { add { } remove { } }

        public event Action<DialogueStreamUpdate>? StreamChanged { add { } remove { } }

        public TaskLoadReport Restore()
        {
            Restored = true;

            return report();
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            calls.Add("session");

            return ValueTask.CompletedTask;
        }
    }

    /// <summary>一套替换解析、装配与服务动作的启动器。</summary>
    private sealed class Harness : IDisposable
    {
        public Harness()
        {
            AssembleSession = _ => new KuroeSessionStartup.Started([], Session);
            Launcher = new ServerLauncher(
                new ServerOutput(Error),
                directory =>
                {
                    Resolved = directory;

                    return ResolveDirectory(directory);
                },
                (paths, logFile) =>
                {
                    Assembled = true;
                    AssembledLogFile = logFile;

                    return AssembleSession(paths);
                },
                (session, url, warnings, failures, logFile) =>
                {
                    Served = true;
                    ServedUrl = url;
                    ServedWarnings = warnings;
                    ServedRecoveryFailures = failures;
                    ServedLogFile = logFile;
                    Calls.Add("serve");

                    return ServeSession(session, url, warnings, failures, logFile);
                });
        }

        public StubSession Session => _session ??= new(() => Report, Calls);

        public StringWriter Error { get; } = new();

        public List<string> Calls { get; } = [];

        public Func<string?, ErrorOr<KuroeWorkspaceLayout>> ResolveDirectory { get; set; } = _ => Paths;

        public Func<KuroeWorkspaceLayout, KuroeSessionStartup> AssembleSession { get; set; }

        public Func<IKuroeSession, string, IReadOnlyList<Error>, IReadOnlyList<Error>, ServerLogFile, Task<int>> ServeSession { get; set; } =
            (_, _, _, _, _) => Task.FromResult(ExitCodes.Success);

        private StubSession? _session;

        public TaskLoadReport Report { get; set; } = new([], [], []);

        public string? Resolved { get; private set; }

        public ServerLogFile? AssembledLogFile { get; private set; }

        public string? ServedUrl { get; private set; }

        public ServerLogFile? ServedLogFile { get; private set; }

        public IReadOnlyList<Error>? ServedWarnings { get; private set; }

        public IReadOnlyList<Error>? ServedRecoveryFailures { get; private set; }

        public bool Assembled { get; private set; }

        public bool Served { get; private set; }

        public ServerLauncher Launcher { get; }

        public void Dispose() => Error.Dispose();
    }
}
