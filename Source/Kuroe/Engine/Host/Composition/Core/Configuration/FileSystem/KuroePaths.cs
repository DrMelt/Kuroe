using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Composition.Configuration.FileSystem;

/// <summary>存储目录下的文件路径。目录由宿主给出，这里不做位置推断。</summary>
public sealed class KuroePaths
{
    private KuroePaths(string directory)
    {
        string root = Path.GetFullPath(directory);
        string kuroe = Path.Combine(root, ".kuroe");
        WorkingDirectory = root;
        ConfigDirectory = Path.Combine(kuroe, "config");
        TasksDirectory = Path.Combine(kuroe, "tasks");
        RecordsDirectory = Path.Combine(TasksDirectory, ".records");
        AssistantDirectory = Path.Combine(kuroe, "assistant");
        AssistantRecordsDirectory = Path.Combine(AssistantDirectory, "records");
        UserSettingsFile = Path.Combine(ConfigDirectory, "settings.json");
        CatalogFile = Path.Combine(ConfigDirectory, "catalog.json");
        HostStartInputsFile = Path.Combine(ConfigDirectory, "hostStartInputs.json");
        LogsDirectory = Path.Combine(kuroe, "logs");
        ServerLogFile = Path.Combine(LogsDirectory, "server.log");
    }

    /// <summary>工作目录根，命令里的文件参数以此为基准。</summary>
    public string WorkingDirectory { get; }

    /// <summary>配置目录，各配置文件的所在目录。</summary>
    public string ConfigDirectory { get; }

    /// <summary>任务目录的根，各任务的工作目录在其下按名字建立。</summary>
    public string TasksDirectory { get; }

    /// <summary>任务存档与租约的目录。</summary>
    public string RecordsDirectory { get; }

    /// <summary>内置助手会话数据的目录。</summary>
    public string AssistantDirectory { get; }

    /// <summary>内置助手会话存档与租约的目录。</summary>
    public string AssistantRecordsDirectory { get; }

    /// <summary>用户层偏好文件。</summary>
    public string UserSettingsFile { get; }

    /// <summary>目录文件，提供商、模型及其凭据都在其中。</summary>
    public string CatalogFile { get; }

    /// <summary>宿主开始输入表文件，按流程名配置哪些开始端口由宿主给值。</summary>
    public string HostStartInputsFile { get; }

    /// <summary>日志目录，各入口的日志文件在其下。</summary>
    public string LogsDirectory { get; }

    /// <summary>服务端日志文件。</summary>
    public string ServerLogFile { get; }

    /// <summary>按存储目录组装文件路径，相对目录按进程当前目录解析。</summary>
    public static KuroePaths At(string directory) => new(directory);

    /// <summary>解析启动参数给出的工作目录：空白用进程当前目录，相对路径转绝对路径，非法路径返回错误。
    /// 进程当前目录只在这里读取，是入口省略工作目录时的唯一取法；工作目录确定后，命令里的文件参数一律相对它解析。</summary>
    public static ErrorOr<KuroePaths> Resolve(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return At(Directory.GetCurrentDirectory());
        }

        try
        {
            return At(Path.GetFullPath(directory));
        }
        catch (ArgumentException)
        {
            return Error.Validation(ErrorCodes.WorkDirectoryInvalid, $"工作目录不是合法路径：{directory}");
        }
    }
}

