using System.Text.Json;
using System.Text.Json.Serialization;
using ErrorOr;

namespace Kuroe.Host.Ability.Forgejo.Configuration;

/// <summary>Forgejo 配置文本的解析与校验。只解析配置文本，不读取令牌，也不访问 API。</summary>
public static class ForgejoConfigs
{
    /// <summary>解析并校验 Forgejo 配置文本。</summary>
    /// <param name="text">配置文本。</param>
    /// <param name="source">配置来源，用于错误说明。</param>
    public static ErrorOr<ForgejoAppConfig> Parse(string text, string source)
    {
        ForgejoConfigDto? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(text, ForgejoConfigJson.Default.ForgejoConfigDto);
        }
        catch (JsonException ex)
        {
            return [ForgejoErrors.Config($"{source}：{ex.Message}")];
        }

        if (parsed is null)
        {
            return [ForgejoErrors.Config($"{source} 的内容是 null。")];
        }

        string tokenEnvironment = parsed.TokenEnvironment?.Trim() ?? string.Empty;
        List<Error> errors = [];
        if (string.IsNullOrWhiteSpace(tokenEnvironment))
        {
            errors.Add(ForgejoErrors.Config($"{source} 必须声明 TokenEnvironment。"));
        }

        ErrorOr<Uri> baseAddress = ParseBaseAddress(parsed.ApiBaseAddress, source);
        if (baseAddress.IsError)
        {
            errors.AddRange(baseAddress.ErrorsOrEmptyList);
        }

        ErrorOr<IReadOnlyDictionary<string, ForgejoPermissionLevel>> permissions =
            ForgejoPermissions.Parse(parsed.Permissions);
        if (permissions.IsError)
        {
            errors.AddRange(permissions.ErrorsOrEmptyList);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        return new ForgejoAppConfig(tokenEnvironment, baseAddress.Value, permissions.Value);
    }

    private static ErrorOr<Uri> ParseBaseAddress(string? text, string source)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [ForgejoErrors.Config($"{source} 必须声明 ApiBaseAddress。")];
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? address)
            || address.Scheme is not ("http" or "https"))
        {
            return [ForgejoErrors.Config($"{source} 的 ApiBaseAddress 必须是绝对 http 或 https 地址。")];
        }

        return address;
    }
}

/// <summary>Forgejo 配置的 JSON 绑定。</summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(ForgejoConfigDto))]
internal sealed partial class ForgejoConfigJson : JsonSerializerContext;

/// <summary>Forgejo 配置文件的形状。</summary>
internal sealed class ForgejoConfigDto
{
    /// <summary>保存 Forgejo 访问令牌的环境变量名。</summary>
    public string? TokenEnvironment { get; set; }

    /// <summary>Forgejo REST API 基础地址。</summary>
    public string? ApiBaseAddress { get; set; }

    /// <summary>已声明的 Forgejo 权限，如 issue=read、repository=write。</summary>
    public Dictionary<string, string?>? Permissions { get; set; }
}
