namespace Kuroe.Host.Platform;

/// <summary>解析后的绝对路径：已归一，不再与模型原文或目录基准混用。</summary>
public readonly record struct ResolvedPath
{
    private readonly string? _value;

    private ResolvedPath(string value) => _value = value;

    /// <summary>绝对路径的文本形式。</summary>
    public string Value => _value ?? string.Empty;

    /// <summary>由绝对路径建立。相对路径与空值不接受。</summary>
    public static ResolvedPath FromAbsolute(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || !Path.IsPathFullyQualified(fullPath))
        {
            throw new ArgumentException($"路径 {fullPath} 不是绝对路径。", nameof(fullPath));
        }

        return new ResolvedPath(Path.GetFullPath(fullPath));
    }

    /// <summary>绝对路径的文本形式。</summary>
    public override string ToString() => Value;
}
