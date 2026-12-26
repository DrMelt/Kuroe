using Microsoft.Extensions.Logging.Console;

namespace Kuroe.Server;

/// <summary>服务端入口的日志配置：控制台输出统一写 stderr，单行无颜色，并追加写入工作目录下的服务端日志文件；日志级别取核心装配的启动配置。</summary>
internal static class ServerLogging
{
    /// <summary>为会话容器追加控制台与日志文件输出，级别由核心装配的启动配置决定。</summary>
    /// <param name="services">会话服务集合。</param>
    /// <param name="logFile">服务端日志文件。</param>
    /// <param name="time">日志时间戳时钟。</param>
    public static void ConfigureSession(IServiceCollection services, ServerLogFile logFile, TimeProvider time)
    {
        services.Configure<ConsoleLoggerOptions>(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        services.AddLogging(builder =>
        {
            builder.AddSimpleConsole(ConfigureFormatter);
            builder.AddProvider(new ServerFileLoggerProvider(logFile, time));
        });
    }

    /// <summary>把网络接口自身的日志导向 stderr 与服务端日志文件。</summary>
    /// <param name="builder">网络接口宿主构建器。</param>
    /// <param name="logFile">服务端日志文件。</param>
    /// <param name="time">日志时间戳时钟。</param>
    public static void ConfigureWeb(WebApplicationBuilder builder, ServerLogFile logFile, TimeProvider time)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(ConfigureFormatter);
        builder.Logging.AddProvider(new ServerFileLoggerProvider(logFile, time));
        builder.Services.Configure<ConsoleLoggerOptions>(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
    }

    private static void ConfigureFormatter(SimpleConsoleFormatterOptions options)
    {
        options.SingleLine = true;
        options.TimestampFormat = "HH:mm:ss ";
        options.ColorBehavior = LoggerColorBehavior.Disabled;
    }
}
