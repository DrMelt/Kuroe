using System.Collections.Frozen;
using Kuroe.Host.Ability.Forgejo.Client;

namespace Kuroe.Host.Ability.Forgejo.Configuration;

/// <summary>Forgejo 访问配置：访问令牌来源、API 基础地址与已声明权限。令牌内容只在组合根按环境变量读出。</summary>
/// <param name="TokenEnvironment">保存 Forgejo 访问令牌的环境变量名。</param>
/// <param name="ApiBaseAddress">Forgejo REST API 基础地址，例如 https://codeberg.org/api/v1/。</param>
/// <param name="Permissions">已声明的 Forgejo 权限级别；为空表示不按本地权限限制操作。</param>
public sealed record ForgejoAppConfig(
    string TokenEnvironment,
    Uri ApiBaseAddress,
    IReadOnlyDictionary<string, ForgejoPermissionLevel>? Permissions = null)
{
    private static FrozenDictionary<string, ForgejoPermissionLevel> EmptyPermissions =>
        FrozenDictionary<string, ForgejoPermissionLevel>.Empty;

    /// <summary>实际使用的 API 基础地址。</summary>
    public Uri BaseAddress => ApiBaseAddress;

    /// <summary>已声明的 Forgejo 权限，未声明时为空。</summary>
    public IReadOnlyDictionary<string, ForgejoPermissionLevel> GrantedPermissions =>
        Permissions ?? EmptyPermissions;

    /// <summary>操作是否在已声明权限范围内。</summary>
    public bool Allows(ForgejoOperation operation) => ForgejoPermissions.Allows(GrantedPermissions, operation);
}
