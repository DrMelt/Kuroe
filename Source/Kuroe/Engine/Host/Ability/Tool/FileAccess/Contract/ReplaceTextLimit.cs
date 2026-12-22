namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>批量替换结果的明细上限，结构化逐文件结果与摘要使用同一上限。</summary>
public static class ReplaceTextLimit
{
    /// <summary>逐文件结果最多返回的文件数。</summary>
    public const int MaxFiles = 200;

    /// <summary>每个文件最多返回的匹配行号数。</summary>
    public const int MaxLinesPerFile = 100;
}