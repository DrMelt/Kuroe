using System.Globalization;
using System.Text;

namespace Kuroe.Server;

/// <summary>把日志条目追加写入服务端日志文件的日志提供程序。</summary>
internal sealed class ServerFileLoggerProvider(ServerLogFile file, TimeProvider time) : ILoggerProvider
{
    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) => new ServerFileLogger(file, time, categoryName);

    /// <inheritdoc/>
    public void Dispose()
    {
    }

    private sealed class ServerFileLogger(ServerLogFile file, TimeProvider time, string categoryName) : ILogger
    {
        /// <inheritdoc/>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        /// <inheritdoc/>
        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        /// <inheritdoc/>
        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            StringBuilder line = new();
            line.Append(time.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
            line.Append(' ');
            line.Append('[').Append(logLevel).Append("] ");
            line.Append(categoryName);
            line.Append('[').Append(eventId.Id.ToString(CultureInfo.InvariantCulture)).Append("] ");
            line.Append(formatter(state, exception));
            if (exception is not null)
            {
                line.Append(Environment.NewLine).Append(exception);
            }

            file.Append(line.ToString());
        }
    }
}
