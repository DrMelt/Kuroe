namespace Kuroe.Host.Ability.GitHub.Client;

/// <summary>一次获取到的安装令牌与失效时刻。</summary>
/// <param name="Token">安装访问令牌。</param>
/// <param name="ExpiresAt">令牌失效时刻。</param>
public sealed record GitHubInstallationToken(string Token, DateTimeOffset ExpiresAt)
{
    /// <summary>在给定时刻是否仍可用，预留刷新窗口。</summary>
    public bool IsUsable(DateTimeOffset now) => ExpiresAt - now > TimeSpan.FromMinutes(1);
}
