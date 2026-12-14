using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>根目录内的文件访问入口：路径解析后返回文件条目对象，文件操作由条目自己控制。</summary>
public interface IFileScope
{
    /// <summary>根目录的绝对路径。</summary>
    ResolvedPath Root { get; }

    /// <summary>路径的展示。空路径即路径基准目录。</summary>
    string Display(PathArgument path);

    /// <summary>已解析路径相对根目录的路径，根目录本身写成 .。解析结果都在根目录内，路径在根目录之外时抛出 ArgumentException。</summary>
    string RelativePath(ResolvedPath path);

    /// <summary>解析路径并返回存在的文件或目录条目。</summary>
    ErrorOr<IResolvedEntry> Entry(PathArgument path);

    /// <summary>解析路径并要求目标是已存在文件。</summary>
    /// <param name="path">相对路径基准目录的路径。</param>
    /// <param name="listFunction">提示里指出的列目录函数名。</param>
    ErrorOr<IResolvedFile> File(PathArgument path, string listFunction = "ListDirectory");

    /// <summary>解析路径并要求目标是已存在目录。</summary>
    /// <param name="path">相对路径基准目录的路径。</param>
    /// <param name="fileFunction">提示里指出的读取函数名。</param>
    ErrorOr<IResolvedDirectory> Directory(PathArgument path, string fileFunction = "ReadFile");

    /// <summary>解析路径并返回文件目标。文件可以不存在，目录存在时拒绝。</summary>
    ErrorOr<IResolvedFile> FileTarget(PathArgument path);
}