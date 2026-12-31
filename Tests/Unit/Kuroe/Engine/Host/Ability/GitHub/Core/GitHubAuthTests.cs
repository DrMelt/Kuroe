using System.Security.Cryptography;
using System.Text;
using ErrorOr;
using Kuroe.Host.Ability.GitHub.Client;
using Kuroe.Host.Ability.GitHub.Configuration;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitHub.Tests;

/// <summary>GitHub App 的 JWT、安装令牌缓存与 API 客户端。</summary>
public sealed class GitHubAuthTests
{
    private static readonly GitHubAppConfig Config = new("12345", "KUROE_GITHUB_APP_PRIVATE_KEY", 77);

    [Fact(DisplayName = "JWT 头部与载荷可解码且签名可验证")]
    public void JwtCarriesIatExpIssAndValidSignature()
    {
        using RSA rsa = RSA.Create(2048);
        string pem = rsa.ExportPkcs8PrivateKeyPem();
        DateTimeOffset now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        string jwt = GitHubAppJwt.Create("12345", pem, now).ThrowIfError();
        string[] parts = jwt.Split('.');
        Assert.Equal(3, parts.Length);

        string header = Encoding.UTF8.GetString(Decode(parts[0]));
        string payload = Encoding.UTF8.GetString(Decode(parts[1]));
        Assert.Contains("\"alg\":\"RS256\"", header, StringComparison.Ordinal);
        Assert.Contains("\"iss\":\"12345\"", payload, StringComparison.Ordinal);
        Assert.Contains($"\"iat\":{now.ToUnixTimeSeconds() - 60}", payload, StringComparison.Ordinal);
        Assert.True(rsa.VerifyData(
            Encoding.UTF8.GetBytes($"{parts[0]}.{parts[1]}"),
            Decode(parts[2]),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1));
    }

    [Fact(DisplayName = "非法私钥报认证错误")]
    public void BadPrivateKeyIsAuthError()
    {
        var result = GitHubAppJwt.Create("12345", "不是私钥", DateTimeOffset.UnixEpoch);

        result.AssertErrorCode(GitHubErrorCodes.Auth);
    }

    [Fact(DisplayName = "安装令牌按安装缓存，第二次不重新请求")]
    public async Task InstallationTokenIsCachedPerInstallation()
    {
        InMemoryTransport transport = new()
        {
            Responder = request => request.Path.EndsWith("access_tokens", StringComparison.Ordinal)
                ? new GitHubApiResponse(201, """{"token":"ghs_abc","expires_at":"2026-01-02T04:04:05Z"}""")
                : new GitHubApiResponse(200, "{}"),
        };
        StubTimeProvider time = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        GitHubInstallationTokenProvider provider = new(Config, () => TestPrivateKey(), transport, time);

        string first = (await provider.GetTokenAsync(null, TestContext.Current.CancellationToken)).ThrowIfError();
        string second = (await provider.GetTokenAsync(null, TestContext.Current.CancellationToken)).ThrowIfError();

        Assert.Equal("ghs_abc", first);
        Assert.Equal("ghs_abc", second);
        GitHubApiRequest request = Assert.Single(transport.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/app/installations/77/access_tokens", request.Path);
    }

    [Fact(DisplayName = "安装令牌过期后重新获取")]
    public async Task InstallationTokenRefreshesWhenExpired()
    {
        InMemoryTransport transport = new()
        {
            Responder = request => new GitHubApiResponse(201, """{"token":"ghs_new","expires_at":"2026-01-02T04:04:05Z"}"""),
        };
        StubTimeProvider time = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        GitHubInstallationTokenProvider provider = new(Config, () => TestPrivateKey(), transport, time);

        await provider.GetTokenAsync(null, TestContext.Current.CancellationToken);
        time.Set(new DateTimeOffset(2026, 1, 2, 4, 3, 30, TimeSpan.Zero));
        await provider.GetTokenAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(2, transport.Requests.Count);
    }

    [Fact(DisplayName = "缺少私钥时报认证错误且不请求")]
    public async Task MissingPrivateKeyFailsWithoutRequest()
    {
        InMemoryTransport transport = new();
        GitHubInstallationTokenProvider provider = new(Config, () => null, transport, TimeProvider.System);

        var result = await provider.GetTokenAsync(null, TestContext.Current.CancellationToken);

        result.AssertErrorCode(GitHubErrorCodes.Auth);
        Assert.Empty(transport.Requests);
    }

    [Fact(DisplayName = "API 客户端带安装令牌发送并返回响应")]
    public async Task ApiClientSendsWithInstallationToken()
    {
        InMemoryTransport transport = new()
        {
            Responder = request => request.Path.EndsWith("access_tokens", StringComparison.Ordinal)
                ? new GitHubApiResponse(201, """{"token":"ghs_abc","expires_at":"2026-01-02T04:04:05Z"}""")
                : new GitHubApiResponse(200, """{"full_name":"o/r"}"""),
        };
        StubTimeProvider time = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        GitHubApiClient client = new(
            new GitHubInstallationTokenProvider(Config, () => TestPrivateKey(), transport, time),
            transport);

        GitHubApiResponse response = (await client.SendAsync(new GitHubInstallation(), "GET", "/repos/o/r", null, TestContext.Current.CancellationToken)).ThrowIfError();

        Assert.Equal(200, response.StatusCode);
        Assert.Equal("ghs_abc", transport.Requests[1].Token);
        Assert.Equal("/repos/o/r", transport.Requests[1].Path);
    }

    [Fact(DisplayName = "安装令牌缓存可显式失效并在下一次重新获取")]
    public async Task InvalidateClearsCachedToken()
    {
        InMemoryTransport transport = new()
        {
            Responder = request => new GitHubApiResponse(201, """{"token":"ghs_abc","expires_at":"2026-01-02T04:04:05Z"}"""),
        };
        StubTimeProvider time = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        GitHubInstallationTokenProvider provider = new(Config, () => TestPrivateKey(), transport, time);

        await provider.GetTokenAsync(null, TestContext.Current.CancellationToken);
        provider.Invalidate(null);
        await provider.GetTokenAsync(null, TestContext.Current.CancellationToken);

        Assert.Equal(2, transport.Requests.Count);
    }

    [Fact(DisplayName = "API 返回 401 时刷新安装令牌并重试一次")]
    public async Task UnauthorizedRefreshesTokenAndRetriesOnce()
    {
        int calls = 0;
        InMemoryTransport transport = new()
        {
            Responder = request =>
            {
                if (request.Path.EndsWith("access_tokens", StringComparison.Ordinal))
                {
                    calls++;
                    return new GitHubApiResponse(
                        201,
                        $$"""{"token":"ghs_{{calls}}","expires_at":"2026-01-02T04:04:05Z"}""");
                }

                return calls == 1
                    ? new GitHubApiResponse(401, """{"message":"Bad credentials"}""")
                    : new GitHubApiResponse(200, """{"full_name":"o/r"}""");
            },
        };
        StubTimeProvider time = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        GitHubApiClient client = new(
            new GitHubInstallationTokenProvider(Config, () => TestPrivateKey(), transport, time),
            transport);

        GitHubApiResponse response = (await client.SendAsync(
            new GitHubInstallation(),
            "GET",
            "/repos/o/r",
            null,
            TestContext.Current.CancellationToken)).ThrowIfError();

        Assert.Equal(200, response.StatusCode);
        Assert.Equal(4, transport.Requests.Count);
        Assert.Equal("ghs_2", transport.Requests[^1].Token);
    }

    [Fact(DisplayName = "刷新后仍返回 401 时不循环重试")]
    public async Task UnauthorizedAfterRefreshReturnsApiError()
    {
        InMemoryTransport transport = new()
        {
            Responder = request => request.Path.EndsWith("access_tokens", StringComparison.Ordinal)
                ? new GitHubApiResponse(201, """{"token":"ghs_abc","expires_at":"2026-01-02T04:04:05Z"}""")
                : new GitHubApiResponse(401, """{"message":"Bad credentials"}"""),
        };
        StubTimeProvider time = new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
        GitHubApiClient client = new(
            new GitHubInstallationTokenProvider(Config, () => TestPrivateKey(), transport, time),
            transport);

        var result = await client.SendAsync(new GitHubInstallation(), "GET", "/repos/o/r", null, TestContext.Current.CancellationToken);

        result.AssertErrorCode(GitHubErrorCodes.Api);
        Assert.Equal(401, GitHubErrors.StatusCode(result.ErrorsOrEmptyList[0]));
        Assert.Equal(4, transport.Requests.Count);
    }

    private static string TestPrivateKey()
    {
        using RSA rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    private static byte[] Decode(string value)
    {
        string padded = value.Replace('-', '+').Replace('_', '/');
        padded += new string('=', (4 - (padded.Length % 4)) % 4);
        return Convert.FromBase64String(padded);
    }

    private sealed class InMemoryTransport : IGitHubApiTransport
    {
        public List<GitHubApiRequest> Requests { get; } = [];

        public Func<GitHubApiRequest, GitHubApiResponse> Responder { get; init; } =
            request => new GitHubApiResponse(200, "{}");

        public Task<ErrorOr<GitHubApiResponse>> SendAsync(
            GitHubApiRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult((ErrorOr<GitHubApiResponse>)Responder(request));
        }
    }
}
