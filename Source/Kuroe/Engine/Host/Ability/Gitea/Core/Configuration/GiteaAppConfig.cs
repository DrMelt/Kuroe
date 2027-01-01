using System.Collections.Frozen;
using Kuroe.Host.Ability.Gitea.Client;

namespace Kuroe.Host.Ability.Gitea.Configuration;

/// <summary>Gitea 访问配置：访问令牌来源、API 基础地址与已声明权限。令牌内容只在组合根按环境变量读出。</summary>
/// <param name="TokenEnvironment">保存 Gitea 访问令牌的环境变量名。</param>
/// <param name="ApiBaseAddress">Gitea REST API 基础地址，例如 https://gitea.example.org/api/v1/。</param>
/// <param name="Permissions">已声明的 Gitea 权限级别；为空表示不按本地权限限制操作。</param>
public sealed record GiteaAppConfig(
    string TokenEnvironment,
    Uri ApiBaseAddress,
    IReadOnlyDictionary<string, GiteaPermissionLevel>? Permissions = null)
{
    private static FrozenDictionary<string, GiteaPermissionLevel> EmptyPermissions =>
        FrozenDictionary<string, GiteaPermissionLevel>.Empty;

    /// <summary>实际使用的 API 基础地址。</summary>
    public Uri BaseAddress => ApiBaseAddress;

    /// <summary>已声明的 Gitea 权限，未声明时为空。</summary>
    public IReadOnlyDictionary<string, GiteaPermissionLevel> GrantedPermissions =>
        Permissions ?? EmptyPermissions;

    /// <summary>操作是否在已声明权限范围内。</summary>
    public bool Allows(GiteaOperation operation) => GiteaPermissions.Allows(GrantedPermissions, operation);
}
