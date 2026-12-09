using System.Text;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;

namespace Kuroe.Host.Ability.Tool.FileAccess.Output;

/// <summary>递归目录列表文本：展示路径、相对条目路径与目录标记，超出条目上限时截断并提示。</summary>
/// <param name="DisplayPath">列举基准的展示路径。</param>
/// <param name="Entries">目录条目，按相对路径序数排序。</param>
public readonly record struct DirectoryTreeText(
    string DisplayPath,
    IReadOnlyList<DirectoryTreeEntry> Entries)
{
    /// <summary>目录列表文本。空目录只返回提示。</summary>
    public override string ToString()
    {
        if (Entries.Count == 0)
        {
            return $"目录 {DisplayPath} 为空。";
        }

        var text = new StringBuilder();
        text.Append($"{DisplayPath} 的条目（{Entries.Count}）：");
        foreach (DirectoryTreeEntry entry in Entries.Take(DirectoryListingLimit.MaxEntries))
        {
            text.Append($"\n  {entry.RelativePath}{(entry.IsDirectory ? "/" : string.Empty)}");
        }

        if (Entries.Count > DirectoryListingLimit.MaxEntries)
        {
            text.Append($"\n…仅列出前 {DirectoryListingLimit.MaxEntries} 条");
        }

        return text.ToString();
    }
}