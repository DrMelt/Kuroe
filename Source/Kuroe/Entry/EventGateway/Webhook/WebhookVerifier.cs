using System.Security.Cryptography;
using System.Text;
using ErrorOr;

using Kuroe.EventGateway.Errors;
namespace Kuroe.EventGateway.Webhook;

/// <summary>各平台的签名校验：GitHub 取 HMAC-SHA256 十六进制摘要并带 sha256= 前缀，GitLab 取固定密钥令牌，
/// Forgejo 与 Gitea 取 HMAC-SHA256 十六进制摘要且不带前缀。</summary>
internal static class WebhookVerifier
{
    private const string GitHubSignatureHeader = "X-Hub-Signature-256";
    private const string GitLabTokenHeader = "X-Gitlab-Token";
    private const string ForgejoSignatureHeader = "X-Forgejo-Signature";
    private const string GiteaSignatureHeader = "X-Gitea-Signature";

    /// <summary>校验 GitHub 原始请求体的签名头，格式要求 sha256= 前缀。</summary>
    public static ErrorOr<Success> GitHub(string secret, byte[] body, Func<string, string?> header)
    {
        string? signature = header(GitHubSignatureHeader);
        if (string.IsNullOrWhiteSpace(signature))
        {
            return [GatewayErrors.HeaderMissing(GitHubSignatureHeader)];
        }

        const string prefix = "sha256=";
        if (!signature.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return [GatewayErrors.SignatureInvalid()];
        }

        return SignatureMatches(secret, body, signature[prefix.Length..]);
    }

    /// <summary>校验 Forgejo 原始请求体的签名头，格式为不带前缀的小写十六进制摘要。</summary>
    public static ErrorOr<Success> Forgejo(string secret, byte[] body, Func<string, string?> header) =>
        SignatureOnly(secret, body, ForgejoSignatureHeader, header);

    /// <summary>校验 Gitea 原始请求体的签名头，格式为不带前缀的小写十六进制摘要。</summary>
    public static ErrorOr<Success> Gitea(string secret, byte[] body, Func<string, string?> header) =>
        SignatureOnly(secret, body, GiteaSignatureHeader, header);

    /// <summary>校验 GitLab 令牌头，常数时间比较。</summary>
    public static ErrorOr<Success> GitLab(string secret, Func<string, string?> header)
    {
        string? token = header(GitLabTokenHeader);
        if (string.IsNullOrWhiteSpace(token))
        {
            return [GatewayErrors.HeaderMissing(GitLabTokenHeader)];
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(secret),
            Encoding.UTF8.GetBytes(token))
            ? Result.Success
            : [GatewayErrors.SignatureInvalid()];
    }

    private static ErrorOr<Success> SignatureOnly(
        string secret,
        byte[] body,
        string headerName,
        Func<string, string?> header)
    {
        string? signature = header(headerName);
        if (string.IsNullOrWhiteSpace(signature))
        {
            return [GatewayErrors.HeaderMissing(headerName)];
        }

        return SignatureMatches(secret, body, signature);
    }

    private static ErrorOr<Success> SignatureMatches(string secret, byte[] body, string signature)
    {
        byte[] expected = Encoding.ASCII.GetBytes(Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret),
            body)).ToLowerInvariant());
        byte[] actual = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());

        return CryptographicOperations.FixedTimeEquals(expected, actual)
            ? Result.Success
            : [GatewayErrors.SignatureInvalid()];
    }
}
