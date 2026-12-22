using ErrorOr;
using Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Library;

/// <summary>跨文件标识冲突：节点定义名与流程名在整个文件集内唯一，重复时给出涉及的文件。
/// 错误元数据给出跨文件冲突作用域，流程名冲突按流程名定位，节点名冲突按节点名定位。</summary>
internal static class FlowFileConflicts
{
    private const string Scope = "file-conflict";
    private const string ScopeKey = FlowErrors.ScopeKey;
    private const string NodeKey = "node";

    /// <summary>检查全部文件，返回流程名与节点名的重复错误。</summary>
    public static List<Error> Check(FlowFileSet files) =>
        [.. DuplicatedFlows(files), .. DuplicatedNodes(files)];

    private static IEnumerable<Error> DuplicatedFlows(FlowFileSet files)
    {
        var entries = files.Files.SelectMany(file =>
            file.Flows.Select(flow => (File: file, Name: FlowName.Create(flow.Name))));
        foreach (var group in entries
            .Where(entry => !entry.Name.IsError)
            .GroupBy(entry => entry.Name.Value)
            .Where(group => group.Count() > 1))
        {
            yield return Error.Validation(
                FlowErrorCodes.FlowName,
                $"流程名重复：{group.Key}，{Paths(group.Select(entry => entry.File))}。",
                new Dictionary<string, object>
                {
                    [ScopeKey] = Scope,
                    [FlowErrors.FlowKey] = group.Key.Value,
                });
        }
    }

    private static IEnumerable<Error> DuplicatedNodes(FlowFileSet files)
    {
        var entries = files.Files.SelectMany(file =>
            file.Nodes.Select(node => (File: file, Node: node)));
        foreach (var group in entries
            .GroupBy(entry => entry.Node.Name, StringComparer.Ordinal)
            .Where(group => group.Key.Length > 0 && group.Count() > 1))
        {
            yield return Error.Validation(
                FlowErrorCodes.FlowEntry,
                $"节点名重复：{group.Key}，{Paths(group.Select(entry => entry.File))}。",
                new Dictionary<string, object>
                {
                    [ScopeKey] = Scope,
                    [NodeKey] = group.Key,
                });
        }
    }

    private static string Paths(IEnumerable<FlowSourceFile> files) =>
        string.Join("、", files.Select(file => file.DisplayPath).Distinct(StringComparer.Ordinal));
}
