using System.Security.Cryptography;
using System.Text;
using ErrorOr;

using Kuroe.EventGateway.Errors;
namespace Kuroe.EventGateway.Webhook;

/// <summary>两个平台的签名校验：GitHub 取 HMAC-SHA256 十六进制摘要，GitLab 取固定密钥令牌。</summary>
internal static class WebhookVerifier
{
    private const string GitHubSignatureHeader = "X-Hub-Signature-256";
    private const string GitLabTokenHeader = "X-Gitlab-Token";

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

        byte[] expected = Encoding.ASCII.GetBytes(Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret),
            body)).ToLowerInvariant());
        byte[] actual = Encoding.ASCII.GetBytes(signature[prefix.Length..].ToLowerInvariant());

        return CryptographicOperations.FixedTimeEquals(expected, actual)
            ? Result.Success
            : [GatewayErrors.SignatureInvalid()];
    }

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
}
