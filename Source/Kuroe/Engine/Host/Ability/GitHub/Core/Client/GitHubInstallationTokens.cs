using System.Collections.Concurrent;
using ErrorOr;
using Kuroe.Host.Ability.GitHub.Configuration;

namespace Kuroe.Host.Ability.GitHub.Client;

/// <summary>GitHub API 传输抽象，便于测试替换，不依赖具体 HTTP 实现。</summary>
public interface IGitHubApiTransport
{
    /// <summary>发送一次请求并返回状态码与 JSON 正文。</summary>
    Task<ErrorOr<GitHubApiResponse>> SendAsync(
        GitHubApiRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>一次 GitHub API 请求。</summary>
/// <param name="Method">HTTP 方法。</param>
/// <param name="Path">相对 API 基础地址的路径，含查询串。</param>
/// <param name="Token">Bearer 令牌。</param>
/// <param name="Body">可选的 JSON 正文。</param>
public sealed record GitHubApiRequest(string Method, string Path, string? Token = null, string? Body = null);

/// <summary>安装令牌提供方：按安装标识换取并缓存短时令牌，按私钥与 App 标识的提供方读取配置与密钥。</summary>
public interface IGitHubInstallationTokenProvider
{
    /// <summary>取某个安装的可用令牌。未给安装标识时使用配置里的默认安装标识。</summary>
    Task<ErrorOr<string>> GetTokenAsync(long? installationId, CancellationToken cancellationToken = default);

    /// <summary>使某个安装的缓存令牌失效，下一次取令牌时重新换取。</summary>
    void Invalidate(long? installationId);
}

/// <summary>按 GitHub App 配置与传输获取安装令牌，按安装标识缓存到失效前。</summary>
/// <param name="config">GitHub App 配置。</param>
/// <param name="privateKey">PEM 私钥文本提供方。</param>
/// <param name="transport">API 传输。</param>
/// <param name="time">时钟。</param>
public sealed class GitHubInstallationTokenProvider(
    GitHubAppConfig config,
    Func<string?> privateKey,
    IGitHubApiTransport transport,
    TimeProvider time) : IGitHubInstallationTokenProvider
{
    private readonly ConcurrentDictionary<long, GitHubInstallationToken> _tokens = new();
    private readonly ConcurrentDictionary<long, SemaphoreSlim> _locks = new();

    /// <inheritdoc/>
    public async Task<ErrorOr<string>> GetTokenAsync(
        long? installationId,
        CancellationToken cancellationToken = default)
    {
        long id = installationId ?? config.InstallationId
            ?? 0;
        if (id <= 0)
        {
            return [GitHubErrors.Auth("未提供安装标识，也无法从配置取得默认安装标识。")];
        }

        DateTimeOffset now = time.GetUtcNow();
        if (_tokens.TryGetValue(id, out GitHubInstallationToken? cached) && cached.IsUsable(now))
        {
            return cached.Token;
        }

        SemaphoreSlim gate = _locks.GetOrAdd(id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            now = time.GetUtcNow();
            if (_tokens.TryGetValue(id, out cached) && cached.IsUsable(now))
            {
                return cached.Token;
            }

            return await FetchAsync(id, now, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc/>
    public void Invalidate(long? installationId)
    {
        long id = installationId ?? config.InstallationId ?? 0;
        if (id > 0)
        {
            _tokens.TryRemove(id, out _);
        }
    }

    private async Task<ErrorOr<string>> FetchAsync(
        long id,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string? pem = privateKey();
        if (string.IsNullOrWhiteSpace(pem))
        {
            return [GitHubErrors.Auth($"缺少 GitHub App 私钥，请设置环境变量 {config.PrivateKeyEnvironment}。")];
        }

        ErrorOr<string> jwt = GitHubAppJwt.Create(config.AppId, pem, now);
        if (jwt.IsError)
        {
            return jwt.ErrorsOrEmptyList;
        }

        ErrorOr<GitHubApiResponse> response = await transport.SendAsync(
            new GitHubApiRequest("POST", $"/app/installations/{id}/access_tokens", jwt.Value),
            cancellationToken).ConfigureAwait(false);
        if (response.IsError)
        {
            return response.ErrorsOrEmptyList;
        }

        if (response.Value.StatusCode is < 200 or > 299)
        {
            return [GitHubErrors.Auth($"获取安装 {id} 的令牌失败，状态码 {response.Value.StatusCode}。")];
        }

        ErrorOr<GitHubInstallationToken> parsed = ParseToken(response.Value.Body, now);
        if (parsed.IsError)
        {
            return parsed.ErrorsOrEmptyList;
        }

        _tokens[id] = parsed.Value;

        return parsed.Value.Token;
    }

    private static ErrorOr<GitHubInstallationToken> ParseToken(string body, DateTimeOffset now)
    {
        try
        {
            GitHubInstallationTokenDto? dto =
                System.Text.Json.JsonSerializer.Deserialize(body, GitHubTokenJson.Default.GitHubInstallationTokenDto);
            if (dto is null || string.IsNullOrWhiteSpace(dto.Token))
            {
                return [GitHubErrors.Auth("安装令牌响应缺少 token。")];
            }

            DateTimeOffset expiresAt = dto.ExpiresAt ?? now.AddMinutes(50);
            return new GitHubInstallationToken(dto.Token, expiresAt);
        }
        catch (System.Text.Json.JsonException ex)
        {
            return [GitHubErrors.Auth($"安装令牌响应不可读：{ex.Message}")];
        }
    }
}

/// <summary>安装令牌响应形状。</summary>
internal sealed class GitHubInstallationTokenDto
{
    /// <summary>令牌文本。</summary>
    [System.Text.Json.Serialization.JsonPropertyName("token")]
    public string? Token { get; set; }

    /// <summary>失效时刻。</summary>
    [System.Text.Json.Serialization.JsonPropertyName("expires_at")]
    public DateTimeOffset? ExpiresAt { get; set; }
}

/// <summary>安装令牌响应的 JSON 绑定。</summary>
[System.Text.Json.Serialization.JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[System.Text.Json.Serialization.JsonSerializable(typeof(GitHubInstallationTokenDto))]
internal sealed partial class GitHubTokenJson : System.Text.Json.Serialization.JsonSerializerContext;
