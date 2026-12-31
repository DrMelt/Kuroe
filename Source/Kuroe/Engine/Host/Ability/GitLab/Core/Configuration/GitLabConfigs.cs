using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;

namespace Kuroe.Host.Ability.GitLab.Configuration;

/// <summary>GitLab 配置文本的解析与校验。只解析配置文本，不读取令牌，也不访问 API。</summary>
public static class GitLabConfigs
{
    /// <summary>解析并校验 GitLab 配置文本。</summary>
    /// <param name="text">配置文本。</param>
    /// <param name="source">配置来源，用于错误说明。</param>
    public static ErrorOr<GitLabAppConfig> Parse(string text, string source)
    {
        GitLabConfigDto? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(text, GitLabConfigJson.Default.GitLabConfigDto);
        }
        catch (JsonException ex)
        {
            return [GitLabErrors.Config($"{source}：{ex.Message}")];
        }

        if (parsed is null)
        {
            return [GitLabErrors.Config($"{source} 的内容是 null。")];
        }

        string tokenEnvironment = parsed.TokenEnvironment?.Trim() ?? string.Empty;
        List<Error> errors = [];
        if (string.IsNullOrWhiteSpace(tokenEnvironment))
        {
            errors.Add(GitLabErrors.Config($"{source} 必须声明 TokenEnvironment。"));
        }

        Uri? baseAddress = null;
        if (!string.IsNullOrWhiteSpace(parsed.ApiBaseAddress))
        {
            if (!Uri.TryCreate(parsed.ApiBaseAddress, UriKind.Absolute, out Uri? address)
                || address.Scheme is not ("http" or "https"))
            {
                errors.Add(GitLabErrors.Config($"{source} 的 ApiBaseAddress 必须是绝对 http 或 https 地址。"));
            }
            else
            {
                baseAddress = address;
            }
        }

        ErrorOr<IReadOnlyDictionary<string, GitLabPermissionLevel>> permissions =
            GitLabPermissions.Parse(parsed.Permissions);
        if (permissions.IsError)
        {
            errors.AddRange(permissions.ErrorsOrEmptyList);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return new GitLabAppConfig(tokenEnvironment, baseAddress, permissions.Value);
    }
}

/// <summary>GitLab 配置的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(GitLabConfigDto))]
internal sealed partial class GitLabConfigJson : JsonSerializerContext;

/// <summary>GitLab 配置文件的形状。</summary>
internal sealed class GitLabConfigDto
{
    /// <summary>保存 GitLab 访问令牌的环境变量名。</summary>
    public string? TokenEnvironment { get; set; }

    /// <summary>GitLab REST API 基础地址。</summary>
    public string? ApiBaseAddress { get; set; }

    /// <summary>已声明的 GitLab 权限，如 read_api=read、api=write。</summary>
    public Dictionary<string, string?>? Permissions { get; set; }
}
