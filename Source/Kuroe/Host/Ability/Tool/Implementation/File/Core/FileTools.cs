using System.Text;
using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePath;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>文件访问工具面共用的路径绑定与写回编码解析。</summary>
internal static class FileTools
{
    /// <summary>文件工具的工作路径模板：路径变量 root 的值。</summary>
    private const string WorkingPathTemplate = "{" + PathVariables.RootName + "}";

    /// <summary>文件工具共用的路径准入：拒绝工作路径下的配置与仓库内部目录。</summary>
    internal static ToolFilePathAccess PathAccess { get; } = new([], [".kuroe", ".git"]);

    /// <summary>按文件工具的工作路径建立文件访问作用域，工作路径同时是路径基准与边界。</summary>
    internal static FileScope Scope(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
    {
        ErrorOr<WorkingPathResolution> resolved = WorkingPath.Resolve(
            workspaceRoot,
            binding.Variable,
            WorkingPathTemplate,
            [PathVariables.RootName]);

        return resolved.IsError
            ? Failed(workspaceRoot, resolved.FirstError.Description, files)
            : new FileScope(
                resolved.Value.Path,
                resolved.Value.Path,
                "路径基准",
                "工作路径",
                files,
                PathAccess);
    }

    /// <summary>按工作区根建立文件访问作用域，工作区根同时是路径基准与边界。</summary>
    internal static FileScope Scope(string workspaceRoot, IWorkspaceFiles files)
    {
        ResolvedPath workspace = WorkspacePath.Absolute(workspaceRoot);

        return new(workspace, workspace, "路径基准", "工作路径", files, PathAccess);
    }

    /// <summary>建立带绑定错误的空作用域，根取工作区根。</summary>
    private static FileScope Failed(string workspaceRoot, string message, IWorkspaceFiles files)
    {
        ResolvedPath workspace = WorkspacePath.Absolute(workspaceRoot);

        return new(workspace, workspace, "路径基准", "工作区", files, PathAccess)
        {
            BindingError = ToolErrors.Path(message),
        };
    }

    /// <summary>解析写回编码。缺省或空白为 UTF-8 无 BOM，只支持 UTF 族编码，未知值给出带实参的详细错误。</summary>
    /// <param name="name">编码名实参。</param>
    /// <param name="parameterName">编码参数名，用于错误文本。</param>
    internal static ErrorOr<Encoding> ParseEncoding(string? name, string parameterName) =>
        string.IsNullOrWhiteSpace(name)
            ? new UTF8Encoding(false)
            : name.Trim().ToLowerInvariant() switch
            {
                "utf-8" => new UTF8Encoding(false),
                "utf-8-bom" => new UTF8Encoding(true),
                "utf-16" => Encoding.Unicode,
                "utf-16be" => Encoding.BigEndianUnicode,
                _ => ToolErrors.Argument($"{parameterName} 只支持 utf-8、utf-8-bom、utf-16、utf-16be，收到 {name}。"),
            };
}
