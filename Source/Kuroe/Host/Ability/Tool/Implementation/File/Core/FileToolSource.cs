using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.FileAccess;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>文件工具源：装配期提供定义，运行期按执行绑定创建本轮可用的文件工具。</summary>
/// <remarks>用文件访问实现与工作区根建立工具源。</remarks>
public sealed class FileToolSource(IWorkspaceFiles files, string workspaceRoot) : ToolSource(Entries(files, workspaceRoot))
{

    /// <summary>按文件访问实现与工作区根建立全部文件工具的条目。</summary>
    private static IReadOnlyList<ToolEntry> Entries(IWorkspaceFiles files, string workspaceRoot) =>
    [
        new(ReadFileTool.Definition,
            (binding, _) => new ReadFileTool(FileTools.Scope(binding, workspaceRoot, files)).Function),
        new(SearchTextTool.Definition,
            (binding, _) => SearchText(binding, files, workspaceRoot)),
        new(ListDirectoryTool.Definition,
            (binding, _) => new ListDirectoryTool(FileTools.Scope(binding, workspaceRoot, files)).Function),
        new(GetFileInfoTool.Definition,
            (binding, _) => new GetFileInfoTool(FileTools.Scope(binding, workspaceRoot, files)).Function),
        new(WriteFileTool.Definition,
            (binding, _) => new WriteFileTool(FileTools.Scope(binding, workspaceRoot, files)).Function),
        new(ReplaceTextTool.Definition,
            (binding, _) => ReplaceText(binding, files, workspaceRoot)),
        new(MoveFileTool.Definition,
            (binding, _) => new MoveFileTool(FileTools.Scope(binding, workspaceRoot, files)).Function),
        new(DeleteFileTool.Definition,
            (binding, _) => new DeleteFileTool(FileTools.Scope(binding, workspaceRoot, files)).Function),
    ];

    /// <summary>用执行绑定的文件访问作用域建立文本搜索函数。</summary>
    private static ToolFunction SearchText(ToolBinding binding, IWorkspaceFiles files, string workspaceRoot)
    {
        FileScope scope = FileTools.Scope(binding, workspaceRoot, files);

        return new SearchTextTool(scope, new FileSearch(scope, FileTools.PathAccess)).Function;
    }

    /// <summary>用执行绑定的文件访问作用域建立批量文本替换函数。</summary>
    private static ToolFunction ReplaceText(ToolBinding binding, IWorkspaceFiles files, string workspaceRoot)
    {
        FileScope scope = FileTools.Scope(binding, workspaceRoot, files);

        return new ReplaceTextTool(scope, new FileReplacer(scope, FileTools.PathAccess)).Function;
    }
}
