using ErrorOr;
using Kuroe.Host.Ability.GitHub.Client;

namespace Kuroe.Host.Ability.GitHub.Configuration;

/// <summary>GitHub App 可声明的权限级别。</summary>
public enum GitHubPermissionLevel
{
    /// <summary>只读。</summary>
    Read,

    /// <summary>读写。</summary>
    Write,
}

/// <summary>GitHub App 权限名与每个操作需要的权限。</summary>
public static class GitHubPermissions
{
    /// <summary>仓库内容权限，读取仓库信息需要。</summary>
    public const string Contents = "contents";

    /// <summary>Issue 权限，Issue 与评论读写需要。</summary>
    public const string Issues = "issues";

    /// <summary>拉取请求权限，读取拉取请求需要。</summary>
    public const string PullRequests = "pull_requests";

    /// <summary>检查权限，创建 Check Run 需要。</summary>
    public const string Checks = "checks";

    /// <summary>操作需要的权限与最低级别。</summary>
    public static IReadOnlyList<(string Name, GitHubPermissionLevel Level)> Requirements(GitHubOperation operation) =>
        operation switch
        {
            GitHubOperation.GetRepository => [(Contents, GitHubPermissionLevel.Read)],
            GitHubOperation.ListIssues => [(Issues, GitHubPermissionLevel.Read)],
            GitHubOperation.GetPullRequest => [(PullRequests, GitHubPermissionLevel.Read)],
            GitHubOperation.CreateIssue => [(Issues, GitHubPermissionLevel.Write)],
            GitHubOperation.CreateIssueComment => [(Issues, GitHubPermissionLevel.Write)],
            GitHubOperation.CreateCheckRun => [(Checks, GitHubPermissionLevel.Write)],
            _ => throw new InvalidOperationException($"未知的 GitHub 操作 {operation}。"),
        };

    /// <summary>按已声明权限判断操作是否可用。权限为空表示不做本地限制。</summary>
    public static bool Allows(
        IReadOnlyDictionary<string, GitHubPermissionLevel> permissions,
        GitHubOperation operation) =>
        permissions.Count == 0
        || Requirements(operation).All(requirement =>
            permissions.TryGetValue(requirement.Name, out GitHubPermissionLevel granted)
            && granted >= requirement.Level);

    /// <summary>按权限过滤可用操作，保持枚举声明序。</summary>
    public static IReadOnlyList<GitHubOperation> AllowedOperations(
        IReadOnlyDictionary<string, GitHubPermissionLevel> permissions) =>
        [.. Enum.GetValues<GitHubOperation>().Where(operation => Allows(permissions, operation))];

    /// <summary>按权限名与级别解析配置文本，未知权限名或级别返回错误。</summary>
    public static ErrorOr<IReadOnlyDictionary<string, GitHubPermissionLevel>> Parse(
        IReadOnlyDictionary<string, string?>? values)
    {
        if (values is null || values.Count == 0)
        {
            return new Dictionary<string, GitHubPermissionLevel>(StringComparer.OrdinalIgnoreCase);
        }

        Dictionary<string, GitHubPermissionLevel> parsed = new(StringComparer.OrdinalIgnoreCase);
        List<Error> errors = [];
        foreach ((string name, string? text) in values)
        {
            string canonical = name.Trim().ToLowerInvariant().Replace('-', '_');
            if (canonical is not (Contents or Issues or PullRequests or Checks))
            {
                errors.Add(GitHubErrors.Config($"不支持的 GitHub 权限 {name}。"));
                continue;
            }

            if (text is null)
            {
                errors.Add(GitHubErrors.Config($"GitHub 权限 {name} 的级别只能是 read 或 write。"));
                continue;
            }

            string trimmed = text.Trim();
            if (trimmed.Equals("read", StringComparison.OrdinalIgnoreCase))
            {
                parsed[canonical] = GitHubPermissionLevel.Read;
            }
            else if (trimmed.Equals("write", StringComparison.OrdinalIgnoreCase))
            {
                parsed[canonical] = GitHubPermissionLevel.Write;
            }
            else
            {
                errors.Add(GitHubErrors.Config($"GitHub 权限 {name} 的级别只能是 read 或 write，当前为 {text}。"));
            }
        }

        return errors.Count > 0 ? errors : parsed;
    }
}
