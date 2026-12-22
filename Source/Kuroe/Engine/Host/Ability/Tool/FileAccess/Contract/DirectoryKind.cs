namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>目录列举的条目类型过滤。</summary>
public enum DirectoryKind
{
    /// <summary>文件与目录都列出。</summary>
    All,

    /// <summary>只列出文件。</summary>
    File,

    /// <summary>只列出目录。</summary>
    Directory,
}