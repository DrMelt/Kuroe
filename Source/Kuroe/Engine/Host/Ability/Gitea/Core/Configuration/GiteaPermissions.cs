using ErrorOr;
using Kuroe.Host.Ability.Gitea.Client;

namespace Kuroe.Host.Ability.Gitea.Configuration;

/// <summary>Gitea 可声明的权限级别。</summary>
public enum GiteaPermissionLevel
{
    /// <summary>只读。</summary>
    Read,

    /// <summary>读写。</summary>
    Write,
}

/// <summary>Gitea 访问权限名与每个操作需要的权限。</summary>
public static class GiteaPermissions
{
    /// <summary>Issue 权限，Issue 与评论读写需要。</summary>
    public const string Issue = "issue";

    /// <summary>仓库权限，仓库信息、拉取请求与提交状态读写需要。</summary>
    public const string Repository = "repository";

    /// <summary>操作需要的权限与最低级别。</summary>
    public static IReadOnlyList<(string Name, GiteaPermissionLevel Level)> Requirements(GiteaOperation operation) =>
        operation switch
        {
            GiteaOperation.GetRepository => [(Repository, GiteaPermissionLevel.Read)],
            GiteaOperation.ListIssues => [(Issue, GiteaPermissionLevel.Read)],
            GiteaOperation.GetIssue => [(Issue, GiteaPermissionLevel.Read)],
            GiteaOperation.GetPullRequest => [(Repository, GiteaPermissionLevel.Read)],
            GiteaOperation.CreateIssue => [(Issue, GiteaPermissionLevel.Write)],
            GiteaOperation.CreateIssueComment => [(Issue, GiteaPermissionLevel.Write)],
            GiteaOperation.CreatePullRequest => [(Repository, GiteaPermissionLevel.Write)],
            GiteaOperation.CreateCommitStatus => [(Repository, GiteaPermissionLevel.Write)],
            _ => throw new InvalidOperationException($"未知的 Gitea 操作 {operation}。"),
        };

    /// <summary>按已声明权限判断操作是否可用。权限为空表示不做本地限制。</summary>
    public static bool Allows(
        IReadOnlyDictionary<string, GiteaPermissionLevel> permissions,
        GiteaOperation operation) =>
        permissions.Count == 0
        || Requirements(operation).All(requirement =>
            permissions.TryGetValue(requirement.Name, out GiteaPermissionLevel granted)
            && granted >= requirement.Level);

    /// <summary>按权限过滤可用操作，保持枚举声明序。</summary>
    public static IReadOnlyList<GiteaOperation> AllowedOperations(
        IReadOnlyDictionary<string, GiteaPermissionLevel> permissions) =>
        [.. Enum.GetValues<GiteaOperation>().Where(operation => Allows(permissions, operation))];

    /// <summary>按权限名与级别解析配置文本，未知权限名或级别返回错误。</summary>
    public static ErrorOr<IReadOnlyDictionary<string, GiteaPermissionLevel>> Parse(
        IReadOnlyDictionary<string, string?>? values)
    {
        if (values is null || values.Count == 0)
        {
            return new Dictionary<string, GiteaPermissionLevel>(StringComparer.OrdinalIgnoreCase);
        }

        Dictionary<string, GiteaPermissionLevel> parsed = new(StringComparer.OrdinalIgnoreCase);
        List<Error> errors = [];
        foreach ((string name, string? text) in values)
        {
            string canonical = name.Trim().ToLowerInvariant().Replace('-', '_');
            if (canonical is not (Issue or Repository))
            {
                errors.Add(GiteaErrors.Config($"不支持的 Gitea 权限 {name}。"));
                continue;
            }

            if (text is null)
            {
                errors.Add(GiteaErrors.Config($"Gitea 权限 {name} 的级别只能是 read 或 write。"));
                continue;
            }

            string trimmed = text.Trim();
            if (trimmed.Equals("read", StringComparison.OrdinalIgnoreCase))
            {
                parsed[canonical] = GiteaPermissionLevel.Read;
            }
            else if (trimmed.Equals("write", StringComparison.OrdinalIgnoreCase))
            {
                parsed[canonical] = GiteaPermissionLevel.Write;
            }
            else
            {
                errors.Add(GiteaErrors.Config($"Gitea 权限 {name} 的级别只能是 read 或 write，当前为 {text}。"));
            }
        }

        return errors.Count > 0 ? errors : parsed;
    }
}
