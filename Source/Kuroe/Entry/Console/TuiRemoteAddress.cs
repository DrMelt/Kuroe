using ErrorOr;

namespace Kuroe.Console;

/// <summary>远程服务端地址的校验与报错文案：只接受 http 或 https 的绝对地址且主机名非空。</summary>
internal static class TuiRemoteAddress
{
    /// <summary>地址格式要求。</summary>
    public const string Requirement = "地址须是 http 或 https 的绝对地址。";

    /// <summary>解析远程服务端地址，不合法时为空。</summary>
    /// <param name="remoteUrl">远程服务端地址。</param>
    public static Uri? Parse(string? remoteUrl) =>
        Uri.TryCreate(remoteUrl, UriKind.Absolute, out Uri? parsed)
        && (string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        && !string.IsNullOrEmpty(parsed.Host)
            ? parsed
            : null;

    /// <summary>地址不合法时的说明。</summary>
    /// <param name="remoteUrl">远程服务端地址。</param>
    public static string InvalidDescription(string? remoteUrl) =>
        $"远端地址不合法：{remoteUrl}。{Requirement}";

    /// <summary>地址不合法时的校验错误。</summary>
    /// <param name="remoteUrl">远程服务端地址。</param>
    public static Error InvalidError(string? remoteUrl) =>
        Error.Validation(TuiErrorCodes.InvalidRemote, InvalidDescription(remoteUrl));
}
