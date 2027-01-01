using System.Security.Cryptography;
using System.Text;
using ErrorOr;
using Xunit;

using Kuroe.EventGateway.Errors;
using Kuroe.EventGateway.Webhook;
namespace Kuroe.EventGateway.Tests;

/// <summary>各平台的签名校验：正确签名、错误签名、缺失请求头与格式。</summary>
public sealed class WebhookVerifierTests
{
    private const string Secret = "top-secret";

    [Fact(DisplayName = "GitHub 正确签名通过校验")]
    public void GitHubAcceptsValidSignature()
    {
        byte[] body = Encoding.UTF8.GetBytes("{}");

        ErrorOr<Success> result = WebhookVerifier.GitHub(
            Secret,
            body,
            name => name == "X-Hub-Signature-256" ? Sign(body) : null);

        Assert.False(result.IsError);
    }

    [Fact(DisplayName = "GitHub 签名不匹配时拒绝")]
    public void GitHubRejectsWrongSignature()
    {
        byte[] body = Encoding.UTF8.GetBytes("{}");

        ErrorOr<Success> result = WebhookVerifier.GitHub(
            Secret,
            body,
            name => name == "X-Hub-Signature-256" ? "sha256=deadbeef" : null);

        Assert.True(result.IsError);
        Assert.Equal(GatewayErrorCodes.Signature, result.ErrorsOrEmptyList[0].Code);
    }

    [Fact(DisplayName = "GitHub 缺少签名头时返回缺少请求头")]
    public void GitHubReportsMissingHeader()
    {
        ErrorOr<Success> result = WebhookVerifier.GitHub(Secret, [1], _ => null);

        Assert.True(result.IsError);
        Assert.Equal(GatewayErrorCodes.HeaderMissing, result.ErrorsOrEmptyList[0].Code);
    }

    [Fact(DisplayName = "GitLab 正确令牌通过，错误令牌拒绝")]
    public void GitLabChecksToken()
    {
        ErrorOr<Success> valid = WebhookVerifier.GitLab(
            Secret,
            name => name == "X-Gitlab-Token" ? Secret : null);
        ErrorOr<Success> invalid = WebhookVerifier.GitLab(
            Secret,
            name => name == "X-Gitlab-Token" ? "wrong" : null);

        Assert.False(valid.IsError);
        Assert.True(invalid.IsError);
        Assert.Equal(GatewayErrorCodes.Signature, invalid.ErrorsOrEmptyList[0].Code);
    }

    [Fact(DisplayName = "Forgejo 与 Gitea 签名不带前缀且不匹配时拒绝")]
    public void ForgejoAndGiteaUseRawHexSignature()
    {
        byte[] body = Encoding.UTF8.GetBytes("{}");
        string raw = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), body)).ToLowerInvariant();

        Assert.False(WebhookVerifier.Forgejo(Secret, body, name => name == "X-Forgejo-Signature" ? raw : null).IsError);
        Assert.False(WebhookVerifier.Gitea(Secret, body, name => name == "X-Gitea-Signature" ? raw : null).IsError);

        ErrorOr<Success> prefixed = WebhookVerifier.Forgejo(Secret, body, name => name == "X-Forgejo-Signature" ? $"sha256={raw}" : null);
        ErrorOr<Success> giteaWrong = WebhookVerifier.Gitea(Secret, body, name => name == "X-Gitea-Signature" ? "deadbeef" : null);
        ErrorOr<Success> missing = WebhookVerifier.Forgejo(Secret, body, _ => null);

        Assert.Equal(GatewayErrorCodes.Signature, prefixed.ErrorsOrEmptyList[0].Code);
        Assert.Equal(GatewayErrorCodes.Signature, giteaWrong.ErrorsOrEmptyList[0].Code);
        Assert.Equal(GatewayErrorCodes.HeaderMissing, missing.ErrorsOrEmptyList[0].Code);
    }

    private static string Sign(byte[] body) =>
        "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), body)).ToLowerInvariant();
}
