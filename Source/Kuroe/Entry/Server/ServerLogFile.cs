using System.Text;

namespace Kuroe.Server;

/// <summary>服务端日志文件的追加写入：每次写入打开并关闭文件，允许多个实例追加与外部读取。</summary>
internal sealed class ServerLogFile(string file)
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);
    private readonly Lock _gate = new();

    /// <summary>日志文件的绝对路径。</summary>
    public string FilePath { get; } = Path.GetFullPath(file);

    /// <summary>追加一行日志，写入失败时不阻断调用方。</summary>
    public void Append(string line)
    {
        lock (_gate)
        {
            try
            {
                string? directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                byte[] bytes = Utf8.GetBytes($"{line}{Environment.NewLine}");
                using FileStream stream = new(
                    FilePath,
                    FileMode.Append,
                    FileAccess.Write,
                    FileShare.ReadWrite | FileShare.Delete);
                stream.Write(bytes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // 日志写入失败不影响服务端处理请求与收口。
            }
        }
    }
}
