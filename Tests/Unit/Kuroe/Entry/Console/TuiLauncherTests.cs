using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Console.Tests;

/// <summary>启动器：判定、解析、装配、恢复、界面与收口的串接，以及各失败点的退出码与 stderr 输出。</summary>
public sealed class TuiLauncherTests
{
    /// <summary>替身装配给出的可用性警告码，只由本用例组的替身给出。</summary>
    private const string StubAvailableWarning = "Stub.FlowAvailableWarning";

    private static readonly KuroeWorkspaceLayout Root = KuroeWorkspaces.At(FixedTestRoot.Of("tui-launcher-tests", "启动器"));

    [Fact(DisplayName = "非交互环境拒绝启动并先于装配")]
    public async Task NonInteractiveEnvironmentIsRejectedBeforeAssembly()
    {
        using Harness harness = new()
        {
            Interactive = false,
            Resolve = _ => throw new InvalidOperationException("非交互环境不应解析工作目录。")
        };

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains(TuiErrorCodes.NotInteractive, harness.Error.ToString());
        Assert.Contains("需要可交互的终端", harness.Error.ToString());
    }

    [Theory(DisplayName = "远程地址不是 http 或 https 的绝对地址时拒绝启动")]
    [InlineData("ftp://example.test")]
    [InlineData("file:///tmp/kuroe")]
    [InlineData("不合法地址")]
    [InlineData("http://")]
    public async Task InvalidRemoteAddressIsRejectedBeforeConnecting(string remoteUrl)
    {
        using Harness harness = new();

        int code = await harness.Launcher.RunAsync(null, remoteUrl);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.False(harness.ShellCreated);
        Assert.Contains(TuiErrorCodes.InvalidRemote, harness.Error.ToString(), StringComparison.Ordinal);
        Assert.Contains("远端地址不合法", harness.Error.ToString(), StringComparison.Ordinal);
    }

    [Fact(DisplayName = "工作目录非法在装配前失败")]
    public async Task InvalidWorkDirectoryFailsBeforeAssembly()
    {
        using Harness harness = new()
        {
            Resolve = _ => [Error.Validation(FlowErrorCodes.WorkDirectoryInvalid, "工作目录不是合法路径。")]
        };

        int code = await harness.Launcher.RunAsync("bad\u0000path");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains(FlowErrorCodes.WorkDirectoryInvalid, harness.Error.ToString());
    }

    [Fact(DisplayName = "装配被拒时写出告警与错误且不进入界面")]
    public async Task RejectedAssemblyReportsWarningsAndErrorsWithoutInterface()
    {
        using Harness harness = new()
        {
            Assemble = _ => new KuroeSessionStartup.Rejected(
                [Error.Validation(StubAvailableWarning, "某流程只有一个实现可用。")],
                [Error.Validation(FlowErrorCodes.FlowAssembly, "流程 默认 没有可用实现。")])
        };

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.False(harness.ShellCreated);
        Assert.False(harness.Session.Disposed);
        Assert.Contains("某流程只有一个实现可用。", harness.Error.ToString());
        Assert.Contains(FlowErrorCodes.FlowAssembly, harness.Error.ToString());
    }

    [Fact(DisplayName = "成功启动先恢复再进入界面，界面结束后收口")]
    public async Task SuccessfulStartRestoresThenRunsInterfaceThenShutsDown()
    {
        using Harness harness = new();
        harness.Assemble = _ => new KuroeSessionStartup.Started(
            [Error.Validation(StubAvailableWarning, "某流程只有一个实现可用。")],
            harness.Session);

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Success, code);
        Assert.True(harness.Session.Restored);
        Assert.True(harness.Session.Disposed);
        Assert.Equal(["shell", "shell-disposed", "session"], harness.Calls);
        Assert.Contains("某流程只有一个实现可用。", harness.Error.ToString());
    }

    [Fact(DisplayName = "恢复失败逐条报错但不阻断进入界面")]
    public async Task RecoveryFailuresAreReportedWithoutBlockingTheInterface()
    {
        using Harness harness = new()
        {
            Report = new TaskLoadReport(
                [],
                [],
                [
                    new TaskLoadFailure(null, "a.json", [Error.Failure(FlowErrorCodes.RecordRead, "读取存档失败。")]),
                    new TaskLoadFailure(null, "b.json", [Error.Failure(FlowErrorCodes.RecordFormat, "存档格式不符。")]),
                ])
        };
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Contains("读取存档失败。", harness.Error.ToString());
        Assert.Contains("存档格式不符。", harness.Error.ToString());
        Assert.Contains("shell", harness.Calls);
    }

    [Fact(DisplayName = "界面抛出的异常仍完成收口并返回非零")]
    public async Task InterfaceFailureStillShutsTheSessionDown()
    {
        using Harness harness = new();
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);
        harness.InterfaceFailure = new InvalidOperationException("界面故障");

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.True(harness.Session.Disposed);
        Assert.Contains(TuiErrorCodes.Internal, harness.Error.ToString());
        Assert.Contains("界面故障", harness.Error.ToString());
    }

    [Fact(DisplayName = "界面抛出的取消异常转为内部错误并完成收口")]
    public async Task InterfaceCancellationBecomesAnInternalFailure()
    {
        using Harness harness = new();
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);
        harness.InterfaceFailure = new OperationCanceledException("界面取消");

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.True(harness.Session.Disposed);
        Assert.Contains(TuiErrorCodes.Internal, harness.Error.ToString());
        Assert.Contains("界面取消", harness.Error.ToString());
    }

    [Fact(DisplayName = "装配抛出的异常转为内部错误码")]
    public async Task AssemblyExceptionsBecomeTheInternalCode()
    {
        using Harness harness = new()
        {
            Assemble = _ => throw new InvalidOperationException("装配故障")
        };

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains(TuiErrorCodes.Internal, harness.Error.ToString());
        Assert.Contains("装配故障", harness.Error.ToString());
    }

    [Fact(DisplayName = "未给出参数时先经启动选择页选定目标")]
    public async Task MissingArgumentsUseTheStartupSelection()
    {
        using Harness harness = new();
        int chosen = 0;
        harness.Choose = () => new TuiSessionTarget.LocalWorkspace("选定目录");
        harness.Resolve = directory =>
        {
            chosen++;
            Assert.Equal("选定目录", directory);

            return Root;
        };
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(1, chosen);
        Assert.True(harness.ShellCreated);
    }

    [Fact(DisplayName = "给出工作目录时直接使用该目录而不进入启动选择页")]
    public async Task WorkDirectoryArgumentSkipsTheStartupSelection()
    {
        using Harness harness = new();
        harness.Choose = () => throw new InvalidOperationException("给出工作目录时不应进入启动选择页。");
        string? resolved = null;
        harness.Resolve = directory =>
        {
            resolved = directory;

            return Root;
        };
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);

        int code = await harness.Launcher.RunAsync("指定目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal("指定目录", resolved);
    }

    [Fact(DisplayName = "命令行远程地址直接经远程客户端工厂建立会话")]
    public async Task RemoteArgumentUsesTheRemoteClientFactory()
    {
        using Harness harness = new();
        harness.Resolve = _ => throw new InvalidOperationException("给出远程地址时不应解析工作目录。");
        harness.Assemble = _ => throw new InvalidOperationException("给出远程地址时不应装配本地会话。");
        harness.CreateRemote = _ => new StubClientSession();

        int code = await harness.Launcher.RunAsync(null, "http://127.0.0.1:9680");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal("http://127.0.0.1:9680/", harness.RemoteAddress?.AbsoluteUri);
        Assert.True(harness.ShellCreated);
    }

    [Fact(DisplayName = "启动选择页取消时不装配也不进入界面")]
    public async Task CancelingTheStartupSelectionExitsWithoutStarting()
    {
        using Harness harness = new()
        {
            Choose = () => null,
            Resolve = _ => throw new InvalidOperationException("取消后不应解析工作目录。"),
            Assemble = _ => throw new InvalidOperationException("取消后不应装配。"),
        };

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Success, code);
        Assert.False(harness.ShellCreated);
        Assert.Empty(harness.Error.ToString());
    }

    [Fact(DisplayName = "切换本地工作目录时保留原会话继续运行并重建界面")]
    public async Task SwitchingLocalWorkDirectoryKeepsThePreviousSession()
    {
        using Harness harness = new();
        List<StubSession> sessions = [];
        harness.Resolve = directory => KuroeWorkspaces.At(directory ?? Root.WorkingDirectory);
        harness.Assemble = paths =>
        {
            StubSession session = new(() => new TaskLoadReport([], [], []), []);
            sessions.Add(session);

            return new KuroeSessionStartup.Started([], session);
        };
        int shells = 0;
        harness.NextRequest = () => shells++ == 0
            ? new TuiShellRequest.Switch(new TuiSessionTarget.LocalWorkspace("另一个目录"))
            : null;

        int code = await harness.Launcher.RunAsync("第一个目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(2, sessions.Count);
        Assert.All(sessions, session => Assert.True(session.Disposed));
        Assert.Equal(["shell", "shell-disposed", "shell", "shell-disposed"], harness.Calls);
    }

    [Fact(DisplayName = "切回已打开的本地会话时复用会话不重新装配")]
    public async Task SwitchingBackReusesTheExistingSession()
    {
        using Harness harness = new();
        List<StubSession> sessions = [];
        harness.Resolve = directory => KuroeWorkspaces.At(directory ?? Root.WorkingDirectory);
        harness.Assemble = paths =>
        {
            StubSession session = new(() => new TaskLoadReport([], [], []), []);
            sessions.Add(session);

            return new KuroeSessionStartup.Started([], session);
        };
        int shells = 0;
        harness.NextRequest = () => shells++ switch
        {
            0 => new TuiShellRequest.Switch(new TuiSessionTarget.LocalWorkspace("另一个目录")),
            1 => new TuiShellRequest.Switch(new TuiSessionTarget.LocalWorkspace("第一个目录")),
            _ => null,
        };

        int code = await harness.Launcher.RunAsync("第一个目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(2, sessions.Count);
        Assert.Equal(3, shells);
        Assert.All(sessions, session => Assert.True(session.Disposed));
        Assert.Equal(
            ["shell", "shell-disposed", "shell", "shell-disposed", "shell", "shell-disposed"],
            harness.Calls);
    }

    [Fact(DisplayName = "关闭其他本地会话不切换当前界面")]
    public async Task ClosingAnotherSessionKeepsTheCurrentInterface()
    {
        using Harness harness = new();
        List<StubSession> sessions = [];
        harness.Resolve = directory => KuroeWorkspaces.At(directory ?? Root.WorkingDirectory);
        harness.Assemble = paths =>
        {
            StubSession session = new(() => new TaskLoadReport([], [], []), []);
            sessions.Add(session);

            return new KuroeSessionStartup.Started([], session);
        };
        int shells = 0;
        (bool FirstDisposed, bool SecondDisposed) observed = default;
        harness.NextRequest = () => shells++ switch
        {
            0 => new TuiShellRequest.Switch(new TuiSessionTarget.LocalWorkspace("另一个目录")),
            1 => new TuiShellRequest.CloseLocal(Path.GetFullPath("另一个目录")),
            _ => Observe(sessions, ref observed),
        };

        int code = await harness.Launcher.RunAsync("第一个目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(3, shells);
        Assert.Equal(2, sessions.Count);
        Assert.Equal((false, true), observed);
        Assert.All(sessions, session => Assert.True(session.Disposed));
        Assert.Equal(
            ["shell", "shell-disposed", "shell", "shell-disposed", "shell", "shell-disposed"],
            harness.Calls);
    }

    [Fact(DisplayName = "关闭当前本地会话后切换到剩余会话并最终释放全部会话")]
    public async Task ClosingTheCurrentSessionSwitchesToARemainingOne()
    {
        using Harness harness = new();
        List<StubSession> sessions = [];
        harness.Resolve = directory => KuroeWorkspaces.At(directory ?? Root.WorkingDirectory);
        harness.Assemble = paths =>
        {
            StubSession session = new(() => new TaskLoadReport([], [], []), []);
            sessions.Add(session);

            return new KuroeSessionStartup.Started([], session);
        };
        int shells = 0;
        harness.NextRequest = () =>
        {
            shells++;
            if (shells == 1)
            {
                return new TuiShellRequest.Switch(new TuiSessionTarget.LocalWorkspace("另一个目录"));
            }

            return shells == 2
                ? new TuiShellRequest.CloseLocal(Path.GetFullPath("另一个目录"))
                : null;
        };

        int code = await harness.Launcher.RunAsync("第一个目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(3, shells);
        Assert.Equal(2, sessions.Count);
        Assert.All(sessions, session => Assert.True(session.Disposed));
        Assert.Equal(
            ["shell", "shell-disposed", "shell", "shell-disposed", "shell", "shell-disposed"],
            harness.Calls);
    }

    [Fact(DisplayName = "关闭当前唯一会话且没有剩余会话时回到启动选择")]
    public async Task ClosingTheLastSessionReturnsToStartupSelection()
    {
        using Harness harness = new();
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);
        int selections = 0;
        harness.Choose = () => selections++ == 0
            ? new TuiSessionTarget.LocalWorkspace(null)
            : null;
        int shells = 0;
        harness.NextRequest = () => shells++ == 0
            ? new TuiShellRequest.CloseLocal(Root.WorkingDirectory)
            : null;

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(2, selections);
        Assert.True(harness.Session.Disposed);
        Assert.Equal(["shell", "shell-disposed", "session"], harness.Calls);
    }

    [Fact(DisplayName = "切换到远程目标时断开原远程会话并保留本地会话")]
    public async Task SwitchingToAServerReleasesOnlyThePreviousRemoteClient()
    {
        using Harness harness = new();
        List<StubClientSession> remotes = [];
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);
        harness.CreateRemote = address =>
        {
            StubClientSession client = new();
            remotes.Add(client);

            return client;
        };
        int shells = 0;
        bool localDisposedAtThirdShell = true;
        harness.NextRequest = () =>
        {
            if (shells++ == 2)
            {
                localDisposedAtThirdShell = harness.Session.Disposed;
            }

            return shells switch
            {
                1 => new TuiShellRequest.Switch(new TuiSessionTarget.Server("http://127.0.0.1:9680")),
                2 => new TuiShellRequest.Switch(new TuiSessionTarget.LocalWorkspace("其他目录")),
                _ => null,
            };
        };
        harness.Resolve = directory => KuroeWorkspaces.At(directory ?? Root.WorkingDirectory);

        int code = await harness.Launcher.RunAsync("工作目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(3, shells);
        StubClientSession remote = Assert.Single(remotes);
        Assert.True(remote.Disposed);
        Assert.False(localDisposedAtThirdShell);
        Assert.True(harness.Session.Disposed);
        Assert.Contains("session", harness.Calls);
    }

    [Fact(DisplayName = "切换远程目标失败时保留当前会话回到原界面")]
    public async Task FailedRemoteSwitchKeepsTheCurrentSession()
    {
        using Harness harness = new();
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);
        int shells = 0;
        harness.NextRequest = () => shells++ == 0
            ? new TuiShellRequest.Switch(new TuiSessionTarget.Server("不合法地址"))
            : null;

        int code = await harness.Launcher.RunAsync("工作目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(2, shells);
        Assert.True(harness.Session.Disposed);
        Assert.Equal(["shell", "shell-disposed", "shell", "shell-disposed", "session"], harness.Calls);
        Assert.Contains(
            harness.Notices,
            notices => notices.Any(error => error.Code == TuiErrorCodes.InvalidRemote));
    }

    [Fact(DisplayName = "多次切换失败只保留最近一次失败通知")]
    public async Task RepeatedSwitchFailuresDoNotAccumulateNotices()
    {
        using Harness harness = new();
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);
        int shells = 0;
        harness.NextRequest = () => shells++ < 2
            ? new TuiShellRequest.Switch(new TuiSessionTarget.Server("不合法地址"))
            : null;

        int code = await harness.Launcher.RunAsync("工作目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(3, harness.Notices.Count);
        Assert.Empty(harness.Notices[0]);
        Assert.All(harness.Notices.Skip(1), notices =>
        {
            Error error = Assert.Single(notices);
            Assert.Equal(TuiErrorCodes.InvalidRemote, error.Code);
        });
    }

    [Fact(DisplayName = "释放当前会话失败映射为内部错误")]
    public async Task CleanupFailureBecomesAnInternalFailure()
    {
        using Harness harness = new();
        harness.Session.DisposeFailure = new InvalidOperationException("释放故障");
        harness.Assemble = _ => new KuroeSessionStartup.Started([], harness.Session);

        int code = await harness.Launcher.RunAsync("工作目录");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.Contains(TuiErrorCodes.Internal, harness.Error.ToString());
        Assert.Contains("释放故障", harness.Error.ToString());
    }

    [Fact(DisplayName = "远程连接失败释放客户端并映射为内部错误")]
    public async Task RemoteConnectFailureDisposesClient()
    {
        using Harness harness = new();
        StubClientSession remote = new()
        {
            ConnectErrors = [Error.Failure("Remote.ConnectFailed", "连接失败。")],
        };
        harness.CreateRemote = _ => remote;

        int code = await harness.Launcher.RunAsync(null, "http://127.0.0.1:9680");

        Assert.Equal(ExitCodes.Failure, code);
        Assert.True(remote.Disposed);
        Assert.Contains("连接失败", harness.Error.ToString());
    }

    [Fact(DisplayName = "关闭当前会话时尾分隔符不影响切换判定")]
    public async Task ClosingTheCurrentSessionWithTrailingSeparatorSwitchesToARemainingOne()
    {
        using Harness harness = new();
        List<StubSession> sessions = [];
        harness.Resolve = directory => KuroeWorkspaces.At(directory ?? Root.WorkingDirectory);
        harness.Assemble = paths =>
        {
            StubSession session = new(() => new TaskLoadReport([], [], []), []);
            sessions.Add(session);

            return new KuroeSessionStartup.Started([], session);
        };
        int shells = 0;
        harness.NextRequest = () =>
        {
            shells++;
            if (shells == 1)
            {
                return new TuiShellRequest.Switch(new TuiSessionTarget.LocalWorkspace("另一个目录"));
            }

            return shells == 2
                ? new TuiShellRequest.CloseLocal(
                    Path.TrimEndingDirectorySeparator(Path.GetFullPath("另一个目录")) + Path.DirectorySeparatorChar)
                : null;
        };

        int code = await harness.Launcher.RunAsync("第一个目录");

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal(3, shells);
        Assert.Equal(2, sessions.Count);
        Assert.All(sessions, session => Assert.True(session.Disposed));
    }

    [Fact(DisplayName = "切换到远程服务端目标时由远程客户端工厂建立并进入界面")]
    public async Task ServerTargetUsesTheRemoteClientFactory()
    {
        using Harness harness = new();
        List<StubClientSession> remotes = [];
        harness.CreateRemote = address =>
        {
            StubClientSession client = new();
            remotes.Add(client);

            return client;
        };
        harness.Choose = () => new TuiSessionTarget.Server("http://127.0.0.1:9680/");

        int code = await harness.Launcher.RunAsync(null);

        Assert.Equal(ExitCodes.Success, code);
        Assert.Equal("http://127.0.0.1:9680/", harness.RemoteAddress?.AbsoluteUri);
        Assert.True(harness.ShellCreated);
        StubClientSession remote = Assert.Single(remotes);
        Assert.True(remote.Disposed);
    }

    private static TuiShellRequest? Observe(
        List<StubSession> sessions,
        ref (bool FirstDisposed, bool SecondDisposed) observed)
    {
        observed = (sessions[0].Disposed, sessions[1].Disposed);

        return null;
    }

    /// <summary>启动器与它使用的替身。全部外部输入由用例逐个给出。</summary>
    private sealed class Harness : IDisposable
    {
        private readonly StringWriter _error = new();
        private readonly List<string> _calls = [];

        public Harness()
        {
            Session = new StubSession(() => Report, _calls);
            Launcher = new TuiLauncher(
                new TuiOutput(_error),
                () => Interactive,
                directory => Resolve(directory),
                paths => Assemble(paths),
                new TuiRecovery(new TuiOutput(_error)),
                CreateShell,
                address =>
                {
                    RemoteAddress = address;

                    return CreateRemote(address);
                },
                () => Choose());
        }

        public TuiLauncher Launcher { get; }

        public StubSession Session { get; }

        public bool Interactive { get; set; } = true;

        public Func<string?, ErrorOr<KuroeWorkspaceLayout>> Resolve { get; set; } = _ => Root;

        public Func<KuroeWorkspaceLayout, KuroeSessionStartup> Assemble { get; set; } =
            _ => throw new InvalidOperationException("用例没有给出装配结果。");

        public Func<TuiSessionTarget?> Choose { get; set; } = () => new TuiSessionTarget.LocalWorkspace(null);

        public Uri? RemoteAddress { get; private set; }

        public Func<Uri, IClientSession> CreateRemote { get; set; } = _ => new StubClientSession();

        public TaskLoadReport Report { get; set; } = new([], [], []);

        public Exception? InterfaceFailure { get; set; }

        public Func<TuiShellRequest?>? NextRequest { get; set; }

        public bool ShellCreated { get; private set; }

        public IReadOnlyList<string> Calls => _calls;

        public List<IReadOnlyList<Error>> Notices { get; } = [];

        public StringWriter Error => _error;

        public void Dispose() => _error.Dispose();

        private ITuiShell CreateShell(
            IClientSession session,
            IReadOnlyList<Error> notices,
            ITuiSessionManagement sessions)
        {
            ShellCreated = true;
            Notices.Add(notices);

            return InterfaceFailure is { } failure ? new ThrowingShell(failure) : new StubShell(_calls, NextRequest);
        }
    }

    /// <summary>运行即抛异常的界面替身。</summary>
    private sealed class ThrowingShell(Exception failure) : ITuiShell
    {
        public TuiShellRequest? Run() => throw failure;

        public void Dispose()
        {
        }
    }

    /// <summary>远程客户端会话替身：按给出的连接结果返回并记录释放。</summary>
    private sealed class StubClientSession : IClientSession
    {
        public bool Disposed { get; private set; }

        public IReadOnlyList<Error>? ConnectErrors { get; init; }

        public IClientTasks Tasks => throw new NotSupportedException();
        public IClientTaskActions Actions => throw new NotSupportedException();
        public IClientPendingDelivery Delivery => throw new NotSupportedException();
        public IClientDialogue Dialogue => throw new NotSupportedException();
        public IClientFlows Flows => throw new NotSupportedException();
        public IClientCatalog Catalog => throw new NotSupportedException();
        public IClientSettings Settings => throw new NotSupportedException();
        public IClientTools Tools => throw new NotSupportedException();
        public StartupSummary Summary { get; } = new("示例模型", 0, 0, 0, 0);
        public DateTimeOffset Now => DateTimeOffset.UnixEpoch;
        public ClientConnectionState Connection { get; } = ClientConnectionState.Connected;
        public event Action<ClientConnectionChange>? ConnectionChanged { add { } remove { } }
        public event Action? ResyncRequired { add { } remove { } }
        public event Action<ExecutionNotice>? NoticeReceived { add { } remove { } }
        public event Action<TaskId>? TaskChanged { add { } remove { } }
        public event Action<DialogueStreamUpdate>? StreamChanged { add { } remove { } }
        public event Action<DialogueTurnArrival>? TurnCompleted { add { } remove { } }
        public Task<ErrorOr<ClientStartup>> ConnectAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ConnectErrors is { Count: > 0 } errors
                ? (ErrorOr<ClientStartup>)[.. errors]
                : new ClientStartup(Summary, [], [], Now));
        public ValueTask DisposeAsync()
        {
            Disposed = true;

            return ValueTask.CompletedTask;
        }
    }
}
