using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;

namespace Kuroe.Host.Ability.GitHub.Client;

/// <summary>GitHub App 的 RS256 JWT 签发。令牌短时有效，由安装令牌提供方按次生成。</summary>
public static class GitHubAppJwt
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(9);
    private static readonly TimeSpan Backdate = TimeSpan.FromSeconds(60);

    /// <summary>用 App 标识与 RSA PEM 私钥签发 JWT。</summary>
    /// <param name="appId">GitHub App 的数字标识。</param>
    /// <param name="privateKeyPem">PEM 格式的 RSA 私钥。</param>
    /// <param name="now">签发时刻。</param>
    public static ErrorOr<string> Create(string appId, string privateKeyPem, DateTimeOffset now)
    {
        RSA? key = null;
        try
        {
            key = RSA.Create();
            key.ImportFromPem(privateKeyPem);
        }
        catch (Exception ex) when (ex is ArgumentException or CryptographicException)
        {
            key?.Dispose();
            return [GitHubErrors.Auth($"GitHub App 私钥不可读：{ex.Message}")];
        }

        using (key)
        {
            long issuedAt = now.ToUnixTimeSeconds() - (long)Backdate.TotalSeconds;
            long expiresAt = now.ToUnixTimeSeconds() + (long)Lifetime.TotalSeconds;
            string header = Base64Url(Encoding.UTF8.GetBytes("""{"alg":"RS256","typ":"JWT"}"""));
            string payload = Base64Url(Encoding.UTF8.GetBytes(
                $"{{\"iat\":{issuedAt},\"exp\":{expiresAt},\"iss\":{JsonSerializer.Serialize(appId, GitHubJwtJson.Default.String)}}}"));
            byte[] unsigned = Encoding.UTF8.GetBytes($"{header}.{payload}");
            byte[] signature;
            try
            {
                signature = key.SignData(unsigned, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            catch (CryptographicException ex)
            {
                return [GitHubErrors.Auth($"GitHub App JWT 签发失败：{ex.Message}")];
            }

            return $"{header}.{payload}.{Base64Url(signature)}";
        }
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}

/// <summary>JWT 中字符串转义的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(string))]
internal sealed partial class GitHubJwtJson : JsonSerializerContext;
