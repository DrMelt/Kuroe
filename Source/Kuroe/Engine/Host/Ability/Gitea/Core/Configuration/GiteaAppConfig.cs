namespace Kuroe.Host.Ability.Gitea.Configuration;

/// <summary>Gitea 访问配置：访问令牌来源与 API 基础地址。令牌内容只在组合根按环境变量读出。</summary>
/// <param name="TokenEnvironment">保存 Gitea 访问令牌的环境变量名。</param>
/// <param name="ApiBaseAddress">Gitea REST API 基础地址，例如 https://gitea.example.org/api/v1/。</param>
public sealed record GiteaAppConfig(
    string TokenEnvironment,
    Uri ApiBaseAddress)
{
    /// <summary>实际使用的 API 基础地址。</summary>
    public Uri BaseAddress => ApiBaseAddress;
}
