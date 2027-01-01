namespace Kuroe.Host.Ability.GitLab.Configuration;

/// <summary>GitLab 访问配置：访问令牌来源与 API 基础地址。令牌内容只在组合根按环境变量读出。</summary>
/// <param name="TokenEnvironment">保存 GitLab 访问令牌的环境变量名。</param>
/// <param name="ApiBaseAddress">GitLab REST API 基础地址，默认 https://gitlab.com/api/v4/。</param>
public sealed record GitLabAppConfig(
    string TokenEnvironment,
    Uri? ApiBaseAddress = null)
{
    /// <summary>默认 API 基础地址。</summary>
    public static Uri DefaultApiBaseAddress { get; } = new("https://gitlab.com/api/v4/");

    /// <summary>实际使用的 API 基础地址。</summary>
    public Uri BaseAddress => ApiBaseAddress ?? DefaultApiBaseAddress;
}
