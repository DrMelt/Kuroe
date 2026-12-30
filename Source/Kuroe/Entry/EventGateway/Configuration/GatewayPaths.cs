using Kuroe.Application.Contract;

namespace Kuroe.EventGateway.Configuration;

/// <summary>事件入口在工作目录下的配置与收件箱位置，不改动核心工作目录布局。</summary>
internal static class GatewayPaths
{
    /// <summary>事件配置文件的路径：工作目录配置目录下的 events.json。</summary>
    public static string ConfigFile(KuroeWorkspaceLayout layout) =>
        Path.Combine(layout.ConfigDirectory, "events.json");

    /// <summary>收件箱目录：工作目录下的 .kuroe/gateway/inbox。</summary>
    public static string InboxDirectory(KuroeWorkspaceLayout layout) =>
        Path.Combine(layout.WorkingDirectory, ".kuroe", "gateway", "inbox");
}
