using ErrorOr;
using Kuroe.Host.Ability.Forgejo.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.Forgejo.Tests;

/// <summary>Forgejo 访问令牌提供方与 API 客户端。</summary>
public sealed class ForgejoApiClientTests
{
    [Fact(DisplayName = "客户端带令牌发送请求并返回响应")]
    public async Task ClientSendsWithToken()
    {
        RecordingTransport transport = new() { Response = new ForgejoApiResponse(200, """{"id":1}""") };
        ForgejoApiClient client = new(new ForgejoAccessTokenProvider(() => "forgejo-abc", "TOKEN"), transport);

        ForgejoApiResponse response = (await client.SendAsync("GET", "/repos/acme/app", null, TestContext.Current.CancellationToken)).ThrowIfError();

        Assert.Equal(200, response.StatusCode);
        ForgejoApiRequest request = Assert.Single(transport.Requests);
        Assert.Equal("forgejo-abc", request.Token);
        Assert.Equal("/repos/acme/app", request.Path);
    }

    [Fact(DisplayName = "缺少令牌时报认证错误且不请求")]
    public async Task MissingTokenFailsWithoutRequest()
    {
        RecordingTransport transport = new();
        ForgejoApiClient client = new(new ForgejoAccessTokenProvider(() => null, "TOKEN"), transport);

        var result = await client.SendAsync("GET", "/repos/acme/app", null, TestContext.Current.CancellationToken);

        result.AssertErrorCode(ForgejoErrorCodes.Auth);
        Assert.Empty(transport.Requests);
    }

    [Fact(DisplayName = "非成功状态返回带状态码与响应说明的 API 错误")]
    public async Task NonSuccessReturnsApiErrorWithStatusAndMessage()
    {
        RecordingTransport transport = new()
        {
            Response = new ForgejoApiResponse(404, """{"message":"Not Found","url":"https://example.invalid"}"""),
        };
        ForgejoApiClient client = new(new ForgejoAccessTokenProvider(() => "token", "TOKEN"), transport);

        var result = await client.SendAsync("GET", "/repos/acme/app", null, TestContext.Current.CancellationToken);

        result.AssertErrorCode(ForgejoErrorCodes.Api);
        Assert.Equal(404, ForgejoErrors.StatusCode(result.ErrorsOrEmptyList[0]));
        Assert.Contains("Not Found", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
    }

    private sealed class RecordingTransport : IForgejoApiTransport
    {
        public List<ForgejoApiRequest> Requests { get; } = [];

        public ForgejoApiResponse Response { get; init; } = new(200, "{}");

        public Task<ErrorOr<ForgejoApiResponse>> SendAsync(
            ForgejoApiRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult((ErrorOr<ForgejoApiResponse>)Response);
        }
    }
}
