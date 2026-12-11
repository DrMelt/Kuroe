namespace Kuroe.Host.FlowIntegration.Examples;

/// <summary>示例安装的错误码。</summary>
internal static class FlowExampleErrorCodes
{
    /// <summary>示例名不存在。</summary>
    public const string Unknown = "FlowExample.Unknown";

    /// <summary>工作目录已有配置目录。</summary>
    public const string ConfigurationExists = "FlowExample.ConfigurationExists";

    /// <summary>安装失败后的清理失败。</summary>
    public const string Rollback = "FlowExample.Rollback";
}