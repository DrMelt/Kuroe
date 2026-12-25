using Microsoft.Extensions.Logging.Console;

namespace Kuroe.Server;

/// <summary>服务端入口的日志配置：控制台输出统一写 stderr，单行无颜色，日志级别取核心装配的启动配置。</summary>
internal static class ServerLogging
{
    /// <summary>为会话容器追加控制台日志输出，级别由核心装配的启动配置决定。</summary>
    public static void ConfigureSession(IServiceCollection services)
    {
        services.Configure<ConsoleLoggerOptions>(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        services.AddLogging(builder => builder.AddSimpleConsole(ConfigureFormatter));
    }

    /// <summary>把网络接口自身的控制台日志导向 stderr。</summary>
    public static void ConfigureWeb(WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(ConfigureFormatter);
        builder.Services.Configure<ConsoleLoggerOptions>(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
    }

    private static void ConfigureFormatter(SimpleConsoleFormatterOptions options)
    {
        options.SingleLine = true;
        options.TimestampFormat = "HH:mm:ss ";
        options.ColorBehavior = LoggerColorBehavior.Disabled;
    }
}
