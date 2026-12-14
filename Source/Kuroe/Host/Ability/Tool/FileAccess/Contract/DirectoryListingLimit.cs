namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>目录列表的输出上限，结构化数据条目与可读摘要使用同一上限。</summary>
public static class DirectoryListingLimit
{
    /// <summary>目录列表返回的条目上限。</summary>
    public const int MaxEntries = 200;
}