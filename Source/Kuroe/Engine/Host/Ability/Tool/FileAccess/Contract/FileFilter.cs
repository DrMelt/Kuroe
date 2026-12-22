using ErrorOr;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>文件与目录的名称筛选：包含模式与排除模式都按名称匹配，排除优先。名称匹配统一区分大小写。</summary>
public sealed class FileFilter
{
    private FileFilter(IReadOnlyList<NamePattern> include, IReadOnlyList<NamePattern> exclude)
    {
        Include = include;
        Exclude = exclude;
    }

    /// <summary>不限制任何名称。</summary>
    public static FileFilter Empty { get; } = new([], []);

    /// <summary>包含模式，空集合表示不限制。</summary>
    public IReadOnlyList<NamePattern> Include { get; }

    /// <summary>排除模式，空集合表示不排除。</summary>
    public IReadOnlyList<NamePattern> Exclude { get; }

    /// <summary>从条目建立名称筛选。空条目、路径分隔符与 . 或 .. 拒绝。</summary>
    /// <param name="include">包含模式，null 或空集合表示不限制。</param>
    /// <param name="exclude">排除模式，null 或空集合表示不排除。</param>
    public static ErrorOr<FileFilter> Create(
        IReadOnlyList<string>? include,
        IReadOnlyList<string>? exclude)
    {
        ErrorOr<IReadOnlyList<NamePattern>> included = Parse(include);
        if (included.IsError)
        {
            return included.ErrorsOrEmptyList;
        }

        ErrorOr<IReadOnlyList<NamePattern>> excluded = Parse(exclude);
        if (excluded.IsError)
        {
            return excluded.ErrorsOrEmptyList;
        }

        return new FileFilter(included.Value, excluded.Value);
    }

    /// <summary>名称是否被排除模式命中。</summary>
    /// <param name="name">文件或目录名称。</param>
    public bool IsExcluded(string name) => Exclude.Any(pattern => pattern.Matches(name));

    /// <summary>名称是否被包含模式接受。包含模式为空时全部接受。</summary>
    /// <param name="name">文件或目录名称。</param>
    public bool IsIncluded(string name) => Include.Count == 0 || Include.Any(pattern => pattern.Matches(name));

    /// <summary>文件是否通过筛选：被包含且未被排除。</summary>
    /// <param name="name">文件名称。</param>
    public bool Matches(string name) => IsIncluded(name) && !IsExcluded(name);

    /// <summary>解析模式条目，保持条目顺序并拒绝非法项。</summary>
    private static ErrorOr<IReadOnlyList<NamePattern>> Parse(IReadOnlyList<string>? patterns)
    {
        if (patterns is null || patterns.Count == 0)
        {
            return Array.Empty<NamePattern>();
        }

        List<NamePattern> parsed = [];
        foreach (string pattern in patterns)
        {
            ErrorOr<NamePattern> name = NamePattern.Create(pattern);
            if (name.IsError)
            {
                return name.ErrorsOrEmptyList;
            }

            parsed.Add(name.Value);
        }

        return parsed;
    }
}