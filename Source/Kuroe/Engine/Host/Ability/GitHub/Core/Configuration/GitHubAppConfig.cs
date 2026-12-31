using System.Collections.Frozen;
using Kuroe.Host.Ability.GitHub.Client;

namespace Kuroe.Host.Ability.GitHub.Configuration;

/// <summary>GitHub App 配置：App 标识、私钥来源、安装标识与 API 基础地址。私钥内容只在组合根按环境变量读出。</summary>
/// <param name="AppId">GitHub App 的数字标识。</param>
/// <param name="PrivateKeyEnvironment">保存 PEM 私钥的环境变量名。</param>
/// <param name="InstallationId">默认安装标识，省略时由载荷里的 installation.id 提供。</param>
/// <param name="ApiBaseAddress">GitHub REST API 基础地址，默认 https://api.github.com。</param>
/// <param name="Permissions">已声明的 GitHub App 权限；为空表示不按本地权限限制操作。</param>
public sealed record GitHubAppConfig(
    string AppId,
    string PrivateKeyEnvironment,
    long? InstallationId = null,
    Uri? ApiBaseAddress = null,
    IReadOnlyDictionary<string, GitHubPermissionLevel>? Permissions = null)
{
    /// <summary>默认 API 基础地址。</summary>
    public static Uri DefaultApiBaseAddress { get; } = new("https://api.github.com/");

    private static FrozenDictionary<string, GitHubPermissionLevel> EmptyPermissions =>
        FrozenDictionary<string, GitHubPermissionLevel>.Empty;

    /// <summary>实际使用的 API 基础地址。</summary>
    public Uri BaseAddress => ApiBaseAddress ?? DefaultApiBaseAddress;

    /// <summary>已声明的 GitHub App 权限，未声明时为空。</summary>
    public IReadOnlyDictionary<string, GitHubPermissionLevel> GrantedPermissions =>
        Permissions ?? EmptyPermissions;

    /// <summary>操作是否在已声明权限范围内。</summary>
    public bool Allows(GitHubOperation operation) => GitHubPermissions.Allows(GrantedPermissions, operation);
}
