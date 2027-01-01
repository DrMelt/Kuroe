using ErrorOr;
using Kuroe.Host.Ability.Gitea.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Gitea.Tests;

/// <summary>Gitea 访问令牌提供方与 API 客户端。</summary>
public sealed class GiteaApiClientTests
{
    [Fact(DisplayName = "客户端带令牌发送请求并返回响应")]
    public async Task ClientSendsWithToken()
    {
        RecordingTransport transport = new() { Response = new GiteaApiResponse(200, """{"id":1}""") };
        GiteaApiClient client = new(new GiteaAccessTokenProvider(() => "gitea-abc", "TOKEN"), transport);

        GiteaApiResponse response = (await client.SendAsync("GET", "/repos/acme/app", null, TestContext.Current.CancellationToken)).ThrowIfError();

        Assert.Equal(200, response.StatusCode);
        GiteaApiRequest request = Assert.Single(transport.Requests);
        Assert.Equal("gitea-abc", request.Token);
        Assert.Equal("/repos/acme/app", request.Path);
    }

    [Fact(DisplayName = "缺少令牌时报认证错误且不请求")]
    public async Task MissingTokenFailsWithoutRequest()
    {
        RecordingTransport transport = new();
        GiteaApiClient client = new(new GiteaAccessTokenProvider(() => null, "TOKEN"), transport);

        var result = await client.SendAsync("GET", "/repos/acme/app", null, TestContext.Current.CancellationToken);

        result.AssertErrorCode(GiteaErrorCodes.Auth);
        Assert.Empty(transport.Requests);
    }

    [Fact(DisplayName = "非成功状态返回带状态码与响应说明的 API 错误")]
    public async Task NonSuccessReturnsApiErrorWithStatusAndMessage()
    {
        RecordingTransport transport = new()
        {
            Response = new GiteaApiResponse(404, """{"message":"Not Found","url":"https://example.invalid"}"""),
        };
        GiteaApiClient client = new(new GiteaAccessTokenProvider(() => "token", "TOKEN"), transport);

        var result = await client.SendAsync("GET", "/repos/acme/app", null, TestContext.Current.CancellationToken);

        result.AssertErrorCode(GiteaErrorCodes.Api);
        Assert.Equal(404, GiteaErrors.StatusCode(result.ErrorsOrEmptyList[0]));
        Assert.Contains("Not Found", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
    }

    private sealed class RecordingTransport : IGiteaApiTransport
    {
        public List<GiteaApiRequest> Requests { get; } = [];

        public GiteaApiResponse Response { get; init; } = new(200, "{}");

        public Task<ErrorOr<GiteaApiResponse>> SendAsync(
            GiteaApiRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult((ErrorOr<GiteaApiResponse>)Response);
        }
    }
}
