using Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;

namespace Kuroe.Host.FlowIntegration.Library.FileSystem;

/// <summary>流程配置文件的命名约定：节点库与流程按后缀区分类别，文件可位于配置目录的任意层级。</summary>
public static class FlowFileNames
{
    /// <summary>节点库文件后缀。</summary>
    public const string NodeSuffix = ".node.json";

    /// <summary>流程文件后缀。</summary>
    public const string FlowSuffix = ".flow.json";

    /// <summary>按文件名判断文件类别，后缀不区分大小写。</summary>
    public static FlowFileKind? KindOf(string path)
    {
        if (path.EndsWith(NodeSuffix, StringComparison.OrdinalIgnoreCase))
        {
            return FlowFileKind.Nodes;
        }

        return path.EndsWith(FlowSuffix, StringComparison.OrdinalIgnoreCase)
            ? FlowFileKind.Flows
            : null;
    }
}