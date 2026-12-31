using System.Collections.Frozen;
using Kuroe.Host.Ability.GitLab.Client;

namespace Kuroe.Host.Ability.GitLab.Configuration;

/// <summary>GitLab 访问配置：访问令牌来源、API 基础地址与已声明权限。令牌内容只在组合根按环境变量读出。</summary>
/// <param name="TokenEnvironment">保存 GitLab 访问令牌的环境变量名。</param>
/// <param name="ApiBaseAddress">GitLab REST API 基础地址，默认 https://gitlab.com/api/v4/。</param>
/// <param name="Permissions">已声明的 GitLab 权限级别；为空表示不按本地权限限制操作。</param>
public sealed record GitLabAppConfig(
    string TokenEnvironment,
    Uri? ApiBaseAddress = null,
    IReadOnlyDictionary<string, GitLabPermissionLevel>? Permissions = null)
{
    /// <summary>默认 API 基础地址。</summary>
    public static Uri DefaultApiBaseAddress { get; } = new("https://gitlab.com/api/v4/");

    private static FrozenDictionary<string, GitLabPermissionLevel> EmptyPermissions =>
        FrozenDictionary<string, GitLabPermissionLevel>.Empty;

    /// <summary>实际使用的 API 基础地址。</summary>
    public Uri BaseAddress => ApiBaseAddress ?? DefaultApiBaseAddress;

    /// <summary>已声明的 GitLab 权限，未声明时为空。</summary>
    public IReadOnlyDictionary<string, GitLabPermissionLevel> GrantedPermissions =>
        Permissions ?? EmptyPermissions;

    /// <summary>操作是否在已声明权限范围内。</summary>
    public bool Allows(GitLabOperation operation) => GitLabPermissions.Allows(GrantedPermissions, operation);
}
