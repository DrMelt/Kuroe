using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.FileAccess;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>文件工具源：装配期提供定义，运行期按执行绑定创建本轮可用的文件工具。</summary>
/// <remarks>用文件访问实现建立工具源。</remarks>
public sealed class FileToolSource(IWorkspaceFiles files) : ToolSource(Entries(files))
{

    /// <summary>按文件访问实现建立全部文件工具的条目。</summary>
    private static IReadOnlyList<ToolEntry> Entries(IWorkspaceFiles files) =>
    [
        new(ReadFileTool.Definition,
            binding => new ReadFileTool(FileTools.Scope(binding, ReadFileTool.Definition, files))),
        new(SearchTextTool.Definition,
            binding => SearchText(binding, SearchTextTool.Definition, files)),
        new(ListDirectoryTool.Definition,
            binding => new ListDirectoryTool(FileTools.Scope(binding, ListDirectoryTool.Definition, files), files)),
        new(GetFileInfoTool.Definition,
            binding => new GetFileInfoTool(FileTools.Scope(binding, GetFileInfoTool.Definition, files), files)),
        new(WriteFileTool.Definition,
            binding => new WriteFileTool(FileTools.Scope(binding, WriteFileTool.Definition, files), files)),
        new(ReplaceTextTool.Definition,
            binding => ReplaceText(binding, ReplaceTextTool.Definition, files)),
        new(MoveFileTool.Definition,
            binding => new MoveFileTool(FileTools.Scope(binding, MoveFileTool.Definition, files), files)),
        new(DeleteFileTool.Definition,
            binding => new DeleteFileTool(FileTools.Scope(binding, DeleteFileTool.Definition, files), files)),
    ];

    /// <summary>用执行绑定的文件访问作用域建立文本搜索工具。</summary>
    private static SearchTextTool SearchText(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
    {
        FileScope scope = FileTools.Scope(binding, definition, files);

        return new SearchTextTool(scope, new FileSearch(scope, FileTools.PathAccess));
    }

    /// <summary>用执行绑定的文件访问作用域建立批量文本替换工具。</summary>
    private static ReplaceTextTool ReplaceText(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
    {
        FileScope scope = FileTools.Scope(binding, definition, files);

        return new ReplaceTextTool(scope, new FileReplacer(scope, FileTools.PathAccess));
    }
}
