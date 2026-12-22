using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>已解析的文件系统条目：删除与移动由条目自己控制。</summary>
public interface IResolvedEntry
{
    /// <summary>条目的绝对路径。</summary>
    ResolvedPath Path { get; }

    /// <summary>条目在工具调用中的展示路径。</summary>
    string Display { get; }

    /// <summary>条目是否为目录。</summary>
    bool IsDirectory { get; }

    /// <summary>删除条目。目录非空且 recursive 为假时拒绝。</summary>
    ErrorOr<Success> Delete(bool recursive);

    /// <summary>把条目移动到目标路径，返回目标路径。目标已存在或目录移入自身子树时拒绝。</summary>
    ErrorOr<ResolvedPath> MoveTo(PathArgument target);
}