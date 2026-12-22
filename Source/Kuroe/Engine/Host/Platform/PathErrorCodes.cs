namespace Kuroe.Host.Platform;

/// <summary>路径参数与路径变量解析的错误码。</summary>
public static class PathErrorCodes
{
    /// <summary>路径参数为空或冒号开头，路径变量未连接、为空或越出工作区。</summary>
    public const string Path = "Path";
}
