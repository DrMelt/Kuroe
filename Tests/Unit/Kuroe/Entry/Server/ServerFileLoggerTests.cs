using Kuroe.TestSupport;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kuroe.Server.Tests;

/// <summary>服务端日志文件：按行追加、包含时间与级别与类别、写入失败不抛出。</summary>
public sealed partial class ServerFileLoggerTests : IDisposable
{
    private const string RootName = "server-file-logger-tests";

    private readonly string _root = FixedTestRoot.Reset(RootName);

    [Fact(DisplayName = "日志条目追加写入文件并包含时间、级别、类别与正文")]
    public void LoggedEntryIsAppendedWithTimestampLevelCategoryAndMessage()
    {
        string file = Path.Combine(_root, ".kuroe", "logs", "server.log");
        ServerFileLoggerProvider provider = new(new ServerLogFile(file), new StubTimeProvider(TestTime.At));
        ILogger logger = provider.CreateLogger("Kuroe.Sample");

        RequestHandled(logger, "/api/tasks");

        string text = File.ReadAllText(file);
        Assert.Contains("2026-01-02T03:04:05.000Z", text, StringComparison.Ordinal);
        Assert.Contains("[Information]", text, StringComparison.Ordinal);
        Assert.Contains("Kuroe.Sample", text, StringComparison.Ordinal);
        Assert.Contains("处理请求 /api/tasks。", text, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "多次写入按顺序追加并保留已有内容")]
    public void MultipleWritesAppendInOrder()
    {
        string file = Path.Combine(_root, "server.log");
        ServerLogFile first = new(file);
        ServerLogFile second = new(file);

        first.Append("一");
        second.Append("二");

        Assert.Equal(["一", "二"], File.ReadAllLines(file));
    }

    [Fact(DisplayName = "日志路径不可写时不抛出异常")]
    public void UnwritableLogPathDoesNotThrow()
    {
        string file = Path.Combine(_root, "blocked");
        Directory.CreateDirectory(file);
        ServerLogFile logFile = new(file);

        logFile.Append("内容");
    }

    public void Dispose() => FixedTestRoot.Remove(RootName);

    [LoggerMessage(Level = LogLevel.Information, Message = "处理请求 {Path}。")]
    private static partial void RequestHandled(ILogger logger, string path);
}
