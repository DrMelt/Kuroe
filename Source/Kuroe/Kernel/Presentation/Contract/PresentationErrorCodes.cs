namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>表现目录的错误码。</summary>
public static class PresentationErrorCodes
{
    /// <summary>执行表现提供者的注册不合法：身份重复或缺少提供者。</summary>
    public const string Provider = "Presentation.Provider";

    /// <summary>执行数据中的载荷无法解码为表现段：执行器身份不符、格式不受支持或负载不可读。</summary>
    public const string Report = "Presentation.Report";

    /// <summary>执行数据缺少展示所需的载荷或载荷无法读取。</summary>
    public const string Data = "Presentation.Data";
}