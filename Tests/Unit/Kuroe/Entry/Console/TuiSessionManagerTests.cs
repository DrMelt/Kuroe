using Kuroe.Application.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Console.Tests;

/// <summary>本地会话管理器：按工作目录复用、规范化路径、关闭判定与释放顺序。</summary>
public sealed class TuiSessionManagerTests
{
    [Fact(DisplayName = "同一工作目录的尾分隔符变体复用同一会话")]
    public async Task TrailingSeparatorVariantsReuseTheSameSession()
    {
        List<StubSession> sessions = [];
        string root = FixedTestRoot.Of("tui-session-manager-tests", "reuse");
        TuiSessionManager manager = new(
            directory => KuroeWorkspaces.At(directory ?? root),
            _ =>
            {
                StubSession session = new(() => new TaskLoadReport([], [], []), []);
                sessions.Add(session);

                return new KuroeSessionStartup.Started([], session);
            });
        await using (manager)
        {
            TuiLocalSessionOpen.Opened first = Assert.IsType<TuiLocalSessionOpen.Opened>(
                await manager.OpenAsync(root, TestContext.Current.CancellationToken));
            TuiLocalSessionOpen.Opened second = Assert.IsType<TuiLocalSessionOpen.Opened>(
                await manager.OpenAsync(root + Path.DirectorySeparatorChar, TestContext.Current.CancellationToken));

            Assert.True(first.Created);
            Assert.False(second.Created);
            Assert.Same(first.Session, second.Session);
            Assert.Single(sessions);
            Assert.Single(manager.LocalSessions);
        }

        Assert.True(Assert.Single(sessions).Disposed);
    }

    [Fact(DisplayName = "关闭当前会话时返回真并释放其余会话")]
    public async Task ClosingTheCurrentSessionReturnsTrue()
    {
        List<StubSession> sessions = [];
        string root = FixedTestRoot.Of("tui-session-manager-tests", "close-current");
        TuiSessionManager manager = new(
            directory => KuroeWorkspaces.At(directory ?? root),
            _ =>
            {
                StubSession session = new(() => new TaskLoadReport([], [], []), []);
                sessions.Add(session);

                return new KuroeSessionStartup.Started([], session);
            });
        await using (manager)
        {
            TuiLocalSessionOpen.Opened opened = Assert.IsType<TuiLocalSessionOpen.Opened>(
                await manager.OpenAsync(root, TestContext.Current.CancellationToken));
            manager.Activate(opened.Session.WorkingDirectory);

            bool closed = await manager.CloseLocalAsync(root + Path.DirectorySeparatorChar);

            Assert.True(closed);
            Assert.Empty(manager.LocalSessions);
        }

        Assert.True(Assert.Single(sessions).Disposed);
    }

    [Fact(DisplayName = "关闭其他会话返回假并保留当前会话")]
    public async Task ClosingAnotherSessionReturnsFalse()
    {
        List<StubSession> sessions = [];
        string first = FixedTestRoot.Of("tui-session-manager-tests", "first");
        string second = FixedTestRoot.Of("tui-session-manager-tests", "second");
        TuiSessionManager manager = new(
            directory => KuroeWorkspaces.At(directory ?? first),
            _ =>
            {
                StubSession session = new(() => new TaskLoadReport([], [], []), []);
                sessions.Add(session);

                return new KuroeSessionStartup.Started([], session);
            });
        await using (manager)
        {
            TuiLocalSessionOpen.Opened current = Assert.IsType<TuiLocalSessionOpen.Opened>(
                await manager.OpenAsync(first, TestContext.Current.CancellationToken));
            manager.Activate(current.Session.WorkingDirectory);
            await manager.OpenAsync(second, TestContext.Current.CancellationToken);

            bool closed = await manager.CloseLocalAsync(second);

            Assert.False(closed);
            TuiSessionInfo remaining = Assert.Single(manager.LocalSessions);
            Assert.True(remaining.Current);
        }

        Assert.All(sessions, session => Assert.True(session.Disposed));
    }

    [Fact(DisplayName = "释放时某个会话失败仍释放其余会话并抛出首异常")]
    public async Task DisposalContinuesAfterAFailure()
    {
        List<StubSession> sessions = [];
        string first = FixedTestRoot.Of("tui-session-manager-tests", "dispose-first");
        string second = FixedTestRoot.Of("tui-session-manager-tests", "dispose-second");
        TuiSessionManager manager = new(
            directory => KuroeWorkspaces.At(directory ?? first),
            _ =>
            {
                StubSession session = new(() => new TaskLoadReport([], [], []), []);
                if (sessions.Count == 0)
                {
                    session.DisposeFailure = new InvalidOperationException("第一个释放失败");
                }

                sessions.Add(session);

                return new KuroeSessionStartup.Started([], session);
            });
        await manager.OpenAsync(first, TestContext.Current.CancellationToken);
        await manager.OpenAsync(second, TestContext.Current.CancellationToken);

        InvalidOperationException failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await manager.DisposeAsync());

        Assert.Equal("第一个释放失败", failure.Message);
        Assert.All(sessions, session => Assert.True(session.Disposed));
    }
}
