namespace Kuroe.Kernel.Presentation.Contract;

/// <summary>表现目录的错误码。</summary>
public static class PresentationErrorCodes
{
    /// <summary>执行表现提供者的注册不合法：身份重复或缺少提供者。</summary>
    public const string Provider = "Presentation.Provider";

    /// <summary>执行报告无法解码为表现段：报告未记录、执行器身份不符、格式不受支持或负载不可读。</summary>
    public const string Report = "Presentation.Report";

    /// <summary>执行器自定义数据无法解码为表现段：格式不受支持或负载不可读。</summary>
    public const string Data = "Presentation.Data";
}