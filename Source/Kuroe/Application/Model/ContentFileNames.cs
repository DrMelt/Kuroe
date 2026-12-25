using ErrorOr;

namespace Kuroe.Application.Model;

/// <summary>内容上传时原文件名的校验：只接受单个文件名，保留全部后缀，不接受路径成分与非法字符。</summary>
public static class ContentFileNames
{
    /// <summary>名字是否为合法的单个文件名。</summary>
    /// <param name="name">客户端给出的原文件名。</param>
    public static bool IsValid(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && !string.Equals(name, ".", StringComparison.Ordinal)
        && !string.Equals(name, "..", StringComparison.Ordinal)
        && !name.Contains('/', StringComparison.Ordinal)
        && !name.Contains('\\', StringComparison.Ordinal)
        && !name.Contains(':', StringComparison.Ordinal)
        && !Path.IsPathRooted(name)
        && !name.Any(char.IsControl)
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    /// <summary>校验原文件名，合法时原样返回，不合法时给出错误值。</summary>
    /// <param name="name">客户端给出的原文件名。</param>
    public static ErrorOr<string> Validate(string? name) =>
        name is not null && IsValid(name) ? name : [ContentFileErrors.InvalidName(name)];
}

/// <summary>内容上传文件名校验的错误构造。</summary>
public static class ContentFileErrors
{
    /// <summary>原文件名不是合法单个文件名。</summary>
    /// <param name="name">客户端给出的原文件名。</param>
    public static Error InvalidName(string? name) =>
        Error.Validation(FlowErrorCodes.RequestInvalid, $"上传文件名不合法：{name}。");
}
