using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Contract;

/// <summary>工具工作路径的解析：按工具实现给出的工作路径模板展开路径变量，结果必须落在工作区内。
/// 模板里的相对路径按路径变量 root 的值解析，没有 root 时按工作区根解析；模板缺省时取 root 的值，没有时取工作区根。</summary>
public static class WorkingPathResolver
{
    /// <summary>解析工作路径与路径变量的绝对取值。任一变量未连接、为空或越出工作区时给出错误。</summary>
    public static ErrorOr<WorkingPathResolution> Resolve(
        ToolBinding binding,
        string? template,
        IReadOnlyList<string> variables)
    {
        Dictionary<string, string> mapping = variables.ToDictionary(name => name, name => name);
        ErrorOr<PathResolution> resolved = PathVariables.Resolve(
            mapping,
            binding.Variable,
            binding.WorkspaceDirectory);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (string.IsNullOrWhiteSpace(template))
        {
            return new WorkingPathResolution(resolved.Value.BaseDirectory, resolved.Value.Variables);
        }

        string expanded = PathTemplate.Expand(template, resolved.Value.Variables);
        if (PathTemplate.Placeholders(expanded).Count > 0)
        {
            return Error.Validation("Tool.WorkingPath", $"工作路径 {template} 含未映射的路径变量。");
        }

        return WorkspacePath.TryResolveWithin(
            binding.WorkspaceDirectory,
            resolved.Value.BaseDirectory,
            expanded,
            out string fullPath)
            ? new WorkingPathResolution(fullPath, resolved.Value.Variables)
            : Error.Validation("Tool.WorkingPath", $"工作路径 {template} 不是工作区内的合法路径。");
    }
}

/// <summary>解析后的工作路径：程序工作目录的绝对路径与路径变量的绝对取值。</summary>
/// <param name="Path">工作路径的绝对路径。</param>
/// <param name="Variables">路径变量名到绝对路径的值。</param>
public sealed record WorkingPathResolution(string Path, IReadOnlyDictionary<string, string> Variables);