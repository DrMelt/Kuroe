namespace Kuroe.Host.Platform;

/// <summary>偏好配置域的错误码。</summary>
public static class SettingsErrorCodes
{
    /// <summary>设置节反序列化失败。</summary>
    public const string Bind = "Settings.Bind";

    /// <summary>读取用户层设置文件失败。</summary>
    public const string UserFile = "Settings.UserFile";

    /// <summary>路径无法写入用户层。</summary>
    public const string Path = "Settings.Path";

    /// <summary>改动后的配置无效。</summary>
    public const string Invalid = "Settings.Invalid";

    /// <summary>内置助手的回复语言为空。</summary>
    public const string Language = "Settings.Language";

    /// <summary>代理值不受支持。</summary>
    public const string Proxy = "Settings.Proxy";

    /// <summary>路径不对应已定义的设置项。</summary>
    public const string Undefined = "Settings.Undefined";

    /// <summary>同一设置项在用户层写成多个大小写变体。</summary>
    public const string DuplicateKey = "Settings.DuplicateKey";

    /// <summary>写入设置文件失败。</summary>
    public const string Write = "Settings.Write";
}
