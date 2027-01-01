namespace Kuroe.Host.Ability.Forgejo.Configuration;

/// <summary>Forgejo 访问配置：访问令牌来源与 API 基础地址。令牌内容只在组合根按环境变量读出。</summary>
/// <param name="TokenEnvironment">保存 Forgejo 访问令牌的环境变量名。</param>
/// <param name="ApiBaseAddress">Forgejo REST API 基础地址，例如 https://codeberg.org/api/v1/。</param>
public sealed record ForgejoAppConfig(
    string TokenEnvironment,
    Uri ApiBaseAddress)
{
    /// <summary>实际使用的 API 基础地址。</summary>
    public Uri BaseAddress => ApiBaseAddress;
}
