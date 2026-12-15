using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Source;

/// <summary>导出资料工具源，导出目录在装配期给出。</summary>
/// <remarks>按导出目录与文件访问实现建立工具源。</remarks>
/// <param name="sourceDirectory">随程序导出的源码与文档目录。</param>
/// <param name="files">文件访问实现。</param>
public sealed class SourceToolSource(string sourceDirectory, IWorkspaceFiles files) : ToolSource(Entries(sourceDirectory, files))
{

    /// <summary>按导出目录与文件访问实现建立全部导出资料工具的条目。</summary>
    private static IReadOnlyList<ToolEntry> Entries(string sourceDirectory, IWorkspaceFiles files) =>
    [
        new(ListSourceDirectoryTool.Definition,
            (_, _) => new ListSourceDirectoryTool(Scope(sourceDirectory, files)).Function),
        new(ReadSourceFileTool.Definition,
            (_, _) => new ReadSourceFileTool(Scope(sourceDirectory, files)).Function),
    ];

    /// <summary>导出目录的只读文件访问作用域。</summary>
    private static FileScope Scope(string sourceDirectory, IWorkspaceFiles files) =>
        new(WorkspacePath.Absolute(sourceDirectory), "导出目录", files);
}
