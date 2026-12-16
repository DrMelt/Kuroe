using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Composition.Configuration;

/// <summary>偏好配置域的错误构造。</summary>
static class SettingsErrors
{
    /// <summary>设置节反序列化失败。</summary>
    public static Error Bind(string message) => Error.Validation(SettingsErrorCodes.Bind, message);

    public static Error UserFile(string path, string message) =>
        Error.Failure(SettingsErrorCodes.UserFile, $"读取 {path} 失败：{message}");

    /// <summary>路径无法写入用户层。</summary>
    public static Error Path(string message) => Error.Validation(SettingsErrorCodes.Path, message);

    /// <summary>模型选择不按路径写入。</summary>
    public static Error ModelPath() => Error.Validation(ErrorCodes.SettingsModelPath, "模型选择不按路径写入。");

    /// <summary>值写成了 JSON null。</summary>
    public static Error NullValue() => Error.Validation(ErrorCodes.SettingsNullValue, "值不能为 null。");

    /// <summary>改动后的配置无法绑定。</summary>
    public static Error Invalid() => Error.Validation(SettingsErrorCodes.Invalid, "改动后的配置无效");

    /// <summary>内置助手的回复语言为空。</summary>
    public static Error Language() => Error.Validation(SettingsErrorCodes.Language, "Assistant:Language 不能为空。");

    /// <summary>代理值不是 system、direct 或受支持的绝对地址。</summary>
    public static Error Proxy(string value) =>
        Error.Validation(SettingsErrorCodes.Proxy, $"Network:Proxy 需要 system、direct 或 http、https、socks 的绝对地址，当前为 {value}。");

    /// <summary>路径不对应已定义的设置项。</summary>
    public static Error Undefined(string path) =>
        Error.Validation(SettingsErrorCodes.Undefined, $"{path} 不是已定义的设置项。");

    /// <summary>同一设置项在用户层写成多个大小写变体。</summary>
    public static Error DuplicateKey(string path) =>
        Error.Validation(SettingsErrorCodes.DuplicateKey, $"用户层中 {path} 出现多个大小写变体，请删除其中一个。");

    public static Error Write(string path, string message) =>
        Error.Failure(SettingsErrorCodes.Write, $"写入 {path} 失败：{message}");
}
