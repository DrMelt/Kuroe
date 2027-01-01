using ErrorOr;
using Kuroe.Host.Ability.Forgejo.Client;

namespace Kuroe.Host.Ability.Forgejo.Configuration;

/// <summary>Forgejo 可声明的权限级别。</summary>
public enum ForgejoPermissionLevel
{
    /// <summary>只读。</summary>
    Read,

    /// <summary>读写。</summary>
    Write,
}

/// <summary>Forgejo 访问权限名与每个操作需要的权限。</summary>
public static class ForgejoPermissions
{
    /// <summary>Issue 权限，Issue 与评论读写需要。</summary>
    public const string Issue = "issue";

    /// <summary>仓库权限，仓库信息、拉取请求与提交状态读写需要。</summary>
    public const string Repository = "repository";

    /// <summary>操作需要的权限与最低级别。</summary>
    public static IReadOnlyList<(string Name, ForgejoPermissionLevel Level)> Requirements(ForgejoOperation operation) =>
        operation switch
        {
            ForgejoOperation.GetRepository => [(Repository, ForgejoPermissionLevel.Read)],
            ForgejoOperation.ListIssues => [(Issue, ForgejoPermissionLevel.Read)],
            ForgejoOperation.GetIssue => [(Issue, ForgejoPermissionLevel.Read)],
            ForgejoOperation.GetPullRequest => [(Repository, ForgejoPermissionLevel.Read)],
            ForgejoOperation.CreateIssue => [(Issue, ForgejoPermissionLevel.Write)],
            ForgejoOperation.CreateIssueComment => [(Issue, ForgejoPermissionLevel.Write)],
            ForgejoOperation.CreatePullRequest => [(Repository, ForgejoPermissionLevel.Write)],
            ForgejoOperation.CreateCommitStatus => [(Repository, ForgejoPermissionLevel.Write)],
            _ => throw new InvalidOperationException($"未知的 Forgejo 操作 {operation}。"),
        };

    /// <summary>按已声明权限判断操作是否可用。权限为空表示不做本地限制。</summary>
    public static bool Allows(
        IReadOnlyDictionary<string, ForgejoPermissionLevel> permissions,
        ForgejoOperation operation) =>
        permissions.Count == 0
        || Requirements(operation).All(requirement =>
            permissions.TryGetValue(requirement.Name, out ForgejoPermissionLevel granted)
            && granted >= requirement.Level);

    /// <summary>按权限过滤可用操作，保持枚举声明序。</summary>
    public static IReadOnlyList<ForgejoOperation> AllowedOperations(
        IReadOnlyDictionary<string, ForgejoPermissionLevel> permissions) =>
        [.. Enum.GetValues<ForgejoOperation>().Where(operation => Allows(permissions, operation))];

    /// <summary>按权限名与级别解析配置文本，未知权限名或级别返回错误。</summary>
    public static ErrorOr<IReadOnlyDictionary<string, ForgejoPermissionLevel>> Parse(
        IReadOnlyDictionary<string, string?>? values)
    {
        if (values is null || values.Count == 0)
        {
            return new Dictionary<string, ForgejoPermissionLevel>(StringComparer.OrdinalIgnoreCase);
        }

        Dictionary<string, ForgejoPermissionLevel> parsed = new(StringComparer.OrdinalIgnoreCase);
        List<Error> errors = [];
        foreach ((string name, string? text) in values)
        {
            string canonical = name.Trim().ToLowerInvariant().Replace('-', '_');
            if (canonical is not (Issue or Repository))
            {
                errors.Add(ForgejoErrors.Config($"不支持的 Forgejo 权限 {name}。"));
                continue;
            }

            if (text is null)
            {
                errors.Add(ForgejoErrors.Config($"Forgejo 权限 {name} 的级别只能是 read 或 write。"));
                continue;
            }

            string trimmed = text.Trim();
            if (trimmed.Equals("read", StringComparison.OrdinalIgnoreCase))
            {
                parsed[canonical] = ForgejoPermissionLevel.Read;
            }
            else if (trimmed.Equals("write", StringComparison.OrdinalIgnoreCase))
            {
                parsed[canonical] = ForgejoPermissionLevel.Write;
            }
            else
            {
                errors.Add(ForgejoErrors.Config($"Forgejo 权限 {name} 的级别只能是 read 或 write，当前为 {text}。"));
            }
        }

        return errors.Count > 0 ? errors : parsed;
    }
}
