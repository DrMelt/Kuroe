using Process;
using Xunit;

namespace Kuroe.Integration.Tests.Process;

/// <summary>进程执行的边界：启动失败、输出与退出码。进程在固定根路径下启动，用例收尾删除该目录。</summary>
public sealed class ProcessRunnerTests : IDisposable
{
    private const string RootName = "process-runner-tests";

    private readonly string _root = FixedTestRoot.Reset(RootName);

    [Fact(DisplayName = "缺少程序时报告启动失败")]
    public void MissingProgramReportsAStartFailure()
    {
        ProcessRunner runner = new();

        Assert.Throws<ProcessStartException>(
            () => runner.Run("kuroe-missing-program", [], _root, TimeSpan.FromSeconds(5)));
    }

    [Fact(DisplayName = "返回进程输出与退出码")]
    public void OutputAndExitCodeAreReturned()
    {
        ProcessRunner runner = new();

        ProcessResult result = runner.Run("dotnet", ["--version"], _root, TimeSpan.FromSeconds(30));

        Assert.False(result.TimedOut);
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"^\d+\.\d+", result.Output.Trim());
    }

    public void Dispose() => FixedTestRoot.Remove(RootName);
}
