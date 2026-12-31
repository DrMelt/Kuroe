using ErrorOr;
using Kuroe.Host.Ability.GitLab.Client;

namespace Kuroe.Host.Ability.GitLab.Configuration;

/// <summary>GitLab 可声明的权限级别。</summary>
public enum GitLabPermissionLevel
{
    /// <summary>只读。</summary>
    Read,

    /// <summary>读写。</summary>
    Write,
}

/// <summary>GitLab 访问权限名与每个操作需要的权限。</summary>
public static class GitLabPermissions
{
    /// <summary>项目读取权限，读取项目与列出 Issue 需要。</summary>
    public const string ReadApi = "read_api";

    /// <summary>API 写权限，创建 Issue、评论与合并请求需要。</summary>
    public const string Api = "api";

    /// <summary>操作需要的权限与最低级别。</summary>
    public static IReadOnlyList<(string Name, GitLabPermissionLevel Level)> Requirements(GitLabOperation operation) =>
        operation switch
        {
            GitLabOperation.GetProject => [(ReadApi, GitLabPermissionLevel.Read)],
            GitLabOperation.ListIssues => [(ReadApi, GitLabPermissionLevel.Read)],
            GitLabOperation.GetIssue => [(ReadApi, GitLabPermissionLevel.Read)],
            GitLabOperation.CreateIssue => [(Api, GitLabPermissionLevel.Write)],
            GitLabOperation.CreateIssueNote => [(Api, GitLabPermissionLevel.Write)],
            GitLabOperation.GetMergeRequest => [(ReadApi, GitLabPermissionLevel.Read)],
            GitLabOperation.CreateMergeRequest => [(Api, GitLabPermissionLevel.Write)],
            _ => throw new InvalidOperationException($"未知的 GitLab 操作 {operation}。"),
        };

    /// <summary>按已声明权限判断操作是否可用。权限为空表示不做本地限制。</summary>
    public static bool Allows(
        IReadOnlyDictionary<string, GitLabPermissionLevel> permissions,
        GitLabOperation operation) =>
        permissions.Count == 0
        || Requirements(operation).All(requirement =>
            permissions.TryGetValue(requirement.Name, out GitLabPermissionLevel granted)
            && granted >= requirement.Level);

    /// <summary>按权限过滤可用操作，保持枚举声明序。</summary>
    public static IReadOnlyList<GitLabOperation> AllowedOperations(
        IReadOnlyDictionary<string, GitLabPermissionLevel> permissions) =>
        [.. Enum.GetValues<GitLabOperation>().Where(operation => Allows(permissions, operation))];

    /// <summary>按权限名与级别解析配置文本，未知权限名或级别返回错误。</summary>
    public static ErrorOr<IReadOnlyDictionary<string, GitLabPermissionLevel>> Parse(
        IReadOnlyDictionary<string, string?>? values)
    {
        if (values is null || values.Count == 0)
        {
            return new Dictionary<string, GitLabPermissionLevel>(StringComparer.OrdinalIgnoreCase);
        }

        Dictionary<string, GitLabPermissionLevel> parsed = new(StringComparer.OrdinalIgnoreCase);
        List<Error> errors = [];
        foreach ((string name, string? text) in values)
        {
            string canonical = name.Trim().ToLowerInvariant().Replace('-', '_');
            if (canonical is not (ReadApi or Api))
            {
                errors.Add(GitLabErrors.Config($"不支持的 GitLab 权限 {name}。"));
                continue;
            }

            if (text is null)
            {
                errors.Add(GitLabErrors.Config($"GitLab 权限 {name} 的级别只能是 read 或 write。"));
                continue;
            }

            string trimmed = text.Trim();
            if (trimmed.Equals("read", StringComparison.OrdinalIgnoreCase))
            {
                if (canonical == Api)
                {
                    errors.Add(GitLabErrors.Config($"GitLab 权限 {name} 只能声明 write。"));
                    continue;
                }

                parsed[canonical] = GitLabPermissionLevel.Read;
            }
            else if (trimmed.Equals("write", StringComparison.OrdinalIgnoreCase))
            {
                parsed[canonical] = GitLabPermissionLevel.Write;
            }
            else
            {
                errors.Add(GitLabErrors.Config($"GitLab 权限 {name} 的级别只能是 read 或 write，当前为 {text}。"));
            }
        }

        return errors.Count > 0 ? errors : parsed;
    }
}
