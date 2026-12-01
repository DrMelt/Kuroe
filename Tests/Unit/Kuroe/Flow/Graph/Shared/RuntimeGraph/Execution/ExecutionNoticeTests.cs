using ErrorOr;
using Xunit;
using Kuroe.Kernel.Execution.Shared.Notice;

namespace Kuroe.Flow.Graph.Shared.Tests.RuntimeGraph.Execution;

/// <summary>执行通知：从错误集合取级别与文本。</summary>
public sealed class ExecutionNoticeTests
{
    [Fact(DisplayName = "执行通知由错误构造")]
    public void ExecutionNotice_builds_from_errors()
    {
        IReadOnlyList<Error> errors = [Error.Failure("A", "一失败"), Error.Failure("B", "二失败")];

        ExecutionNotice notice = ExecutionNotice.From(errors, "启动失败");

        Assert.Equal(NoticeLevel.Error, notice.Level);
        Assert.Equal("启动失败：一失败；二失败", notice.Text);
    }
}
