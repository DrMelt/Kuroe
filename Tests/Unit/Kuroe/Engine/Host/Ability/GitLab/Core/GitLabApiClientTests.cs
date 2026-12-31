using ErrorOr;
using Kuroe.Host.Ability.GitLab.Client;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Host.Ability.GitLab.Tests;

/// <summary>GitLab 访问令牌提供方与 API 客户端。</summary>
public sealed class GitLabApiClientTests
{
    [Fact(DisplayName = "客户端带令牌发送请求并返回响应")]
    public async Task ClientSendsWithToken()
    {
        RecordingTransport transport = new() { Response = new GitLabApiResponse(200, """{"id":1}""") };
        GitLabApiClient client = new(new GitLabAccessTokenProvider(() => "glpat-abc", "TOKEN"), transport);

        GitLabApiResponse response = (await client.SendAsync("GET", "/projects/g%2Fr", null, TestContext.Current.CancellationToken)).ThrowIfError();

        Assert.Equal(200, response.StatusCode);
        GitLabApiRequest request = Assert.Single(transport.Requests);
        Assert.Equal("glpat-abc", request.Token);
        Assert.Equal("/projects/g%2Fr", request.Path);
    }

    [Fact(DisplayName = "缺少令牌时报认证错误且不请求")]
    public async Task MissingTokenFailsWithoutRequest()
    {
        RecordingTransport transport = new();
        GitLabApiClient client = new(new GitLabAccessTokenProvider(() => null, "TOKEN"), transport);

        var result = await client.SendAsync("GET", "/projects/g%2Fr", null, TestContext.Current.CancellationToken);

        result.AssertErrorCode(GitLabErrorCodes.Auth);
        Assert.Empty(transport.Requests);
    }

    [Fact(DisplayName = "非成功状态返回带状态码与响应说明的 API 错误")]
    public async Task NonSuccessReturnsApiErrorWithStatusAndMessage()
    {
        RecordingTransport transport = new()
        {
            Response = new GitLabApiResponse(404, """{"message":"404 Project Not Found"}"""),
        };
        GitLabApiClient client = new(new GitLabAccessTokenProvider(() => "token", "TOKEN"), transport);

        var result = await client.SendAsync("GET", "/projects/g%2Fr", null, TestContext.Current.CancellationToken);

        result.AssertErrorCode(GitLabErrorCodes.Api);
        Assert.Equal(404, GitLabErrors.StatusCode(result.ErrorsOrEmptyList[0]));
        Assert.Contains("404 Project Not Found", result.ErrorsOrEmptyList[0].Description, StringComparison.Ordinal);
    }

    private sealed class RecordingTransport : IGitLabApiTransport
    {
        public List<GitLabApiRequest> Requests { get; } = [];

        public GitLabApiResponse Response { get; init; } = new(200, "{}");

        public Task<ErrorOr<GitLabApiResponse>> SendAsync(
            GitLabApiRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult((ErrorOr<GitLabApiResponse>)Response);
        }
    }
}
