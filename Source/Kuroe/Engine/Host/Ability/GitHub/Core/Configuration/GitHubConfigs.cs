using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;

namespace Kuroe.Host.Ability.GitHub.Configuration;

/// <summary>GitHub App 配置文本的解析与校验。只解析配置文本，不读取私钥，也不访问 API。</summary>
public static class GitHubConfigs
{
    /// <summary>解析并校验 GitHub App 配置文本。</summary>
    /// <param name="text">配置文本。</param>
    /// <param name="source">配置来源，用于错误说明。</param>
    public static ErrorOr<GitHubAppConfig> Parse(string text, string source)
    {
        GitHubConfigDto? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(text, GitHubConfigJson.Default.GitHubConfigDto);
        }
        catch (JsonException ex)
        {
            return [GitHubErrors.Config($"{source}：{ex.Message}")];
        }

        if (parsed is null)
        {
            return [GitHubErrors.Config($"{source} 的内容是 null。")];
        }

        string appId = parsed.AppId?.Trim() ?? string.Empty;
        string privateKeyEnvironment = parsed.PrivateKeyEnvironment?.Trim() ?? string.Empty;
        List<Error> errors = [];
        if (string.IsNullOrWhiteSpace(appId))
        {
            errors.Add(GitHubErrors.Config($"{source} 必须声明 AppId。"));
        }

        if (string.IsNullOrWhiteSpace(privateKeyEnvironment))
        {
            errors.Add(GitHubErrors.Config($"{source} 必须声明 PrivateKeyEnvironment。"));
        }

        if (parsed.InstallationId is <= 0)
        {
            errors.Add(GitHubErrors.Config($"{source} 的 InstallationId 必须是正整数。"));
        }

        Uri? baseAddress = null;
        if (!string.IsNullOrWhiteSpace(parsed.ApiBaseAddress))
        {
            if (!Uri.TryCreate(parsed.ApiBaseAddress, UriKind.Absolute, out Uri? address)
                || address.Scheme is not ("http" or "https"))
            {
                errors.Add(GitHubErrors.Config($"{source} 的 ApiBaseAddress 必须是绝对 http 或 https 地址。"));
            }
            else
            {
                baseAddress = address;
            }
        }

        ErrorOr<IReadOnlyDictionary<string, GitHubPermissionLevel>> permissions =
            GitHubPermissions.Parse(parsed.Permissions);
        if (permissions.IsError)
        {
            errors.AddRange(permissions.ErrorsOrEmptyList);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return new GitHubAppConfig(
            appId,
            privateKeyEnvironment,
            parsed.InstallationId,
            baseAddress,
            permissions.Value);
    }
}

/// <summary>GitHub 配置的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(GitHubConfigDto))]
internal sealed partial class GitHubConfigJson : JsonSerializerContext;

/// <summary>GitHub 配置文件的形状。</summary>
internal sealed class GitHubConfigDto
{
    /// <summary>GitHub App 的数字标识。</summary>
    public string? AppId { get; set; }

    /// <summary>保存 PEM 私钥的环境变量名。</summary>
    public string? PrivateKeyEnvironment { get; set; }

    /// <summary>默认安装标识，省略时由载荷里的 installation.id 提供。</summary>
    public long? InstallationId { get; set; }

    /// <summary>GitHub REST API 基础地址。</summary>
    public string? ApiBaseAddress { get; set; }

    /// <summary>已声明的 GitHub App 权限，如 contents=read、issues=write。</summary>
    public Dictionary<string, string?>? Permissions { get; set; }
}
