using ErrorOr;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Library.FileSystem;

/// <summary>节点库与流程文件存取域的错误构造。</summary>
static class FlowFileErrors
{
    public static Error Read(string path, string message) =>
        Error.Failure(FlowErrorCodes.FlowRead, $"读取 {path} 失败：{message}");

    /// <summary>配置目录不可读。</summary>
    public static Error Directory(string path, string message) =>
        Error.Failure(FlowErrorCodes.FlowRead, $"读取目录 {path} 失败：{message}");

    /// <summary>导入文件的后缀不是流程文件或节点库文件。</summary>
    public static Error Kind(string path) =>
        Error.Validation(
            FlowErrorCodes.FlowFormat,
            $"文件 {path} 必须以 {FlowFileNames.NodeSuffix} 或 {FlowFileNames.FlowSuffix} 结尾。");

    public static Error Write(string path, string message) =>
        Error.Failure(FlowErrorCodes.FlowWrite, $"写入 {path} 失败：{message}");

    /// <summary>文件不是合法的 JSON 形状。</summary>
    public static Error Format(string message) => Error.Validation(FlowErrorCodes.FlowFormat, message);

    /// <summary>导入的文件参数不是合法路径。</summary>
    public static Error InvalidPath(string path, string message) =>
        Error.Validation(FlowErrorCodes.FlowInvalidPath, $"文件参数不是合法路径：{path}（{message}）");
}
