namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>递归列举的目录条目：相对列举基准的路径与类型。</summary>
/// <param name="RelativePath">相对列举基准的路径。</param>
/// <param name="IsDirectory">条目是否为目录。</param>
public readonly record struct DirectoryTreeEntry(string RelativePath, bool IsDirectory);