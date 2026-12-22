namespace Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;

/// <summary>配置目录下的流程文件集合：按相对路径排序，提供按路径查找与替换。</summary>
public sealed record FlowFileSet(IReadOnlyList<FlowSourceFile> Files)
{
    /// <summary>空文件集。</summary>
    public static FlowFileSet Empty { get; } = new([]);

    /// <summary>按完整路径查找文件，不存在时为空。</summary>
    public FlowSourceFile? Find(string path) =>
        Files.FirstOrDefault(file => PathEquals(file.Path, path));

    /// <summary>替换同路径文件，按相对路径重新排序。</summary>
    public FlowFileSet Replace(FlowSourceFile file) =>
        new(
        [
            .. Files
                .Where(existing => !PathEquals(existing.Path, file.Path))
                .Append(file)
                .OrderBy(existing => existing.DisplayPath, StringComparer.Ordinal),
        ]);

    private static bool PathEquals(string left, string right) =>
        string.Equals(
            Path.GetFullPath(left),
            Path.GetFullPath(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
