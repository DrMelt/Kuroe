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
                CreateShell);
        }

        public TuiLauncher Launcher { get; }

        public StubSession Session { get; }

        public bool Interactive { get; set; } = true;

        public Func<string?, ErrorOr<KuroeWorkspaceLayout>> Resolve { get; set; } = _ => Root;

        public Func<KuroeWorkspaceLayout, KuroeSessionStartup> Assemble { get; set; } =
            _ => throw new InvalidOperationException("用例没有给出装配结果。");

        public TaskLoadReport Report { get; set; } = new([], [], []);

        public Exception? InterfaceFailure { get; set; }

        public bool ShellCreated { get; private set; }

        public IReadOnlyList<string> Calls => _calls;

        public StringWriter Error => _error;

        public void Dispose() => _error.Dispose();

        private ITuiShell CreateShell(IClientSession session, IReadOnlyList<Error> notices)
        {
            ShellCreated = true;

            return InterfaceFailure is { } failure ? new ThrowingShell(failure) : new StubShell(_calls);
        }
    }

    /// <summary>运行即抛异常的界面替身。</summary>
    private sealed class ThrowingShell(Exception failure) : ITuiShell
    {
        public void Run() => throw failure;

        public void Dispose()
        {
        }
    }
}
