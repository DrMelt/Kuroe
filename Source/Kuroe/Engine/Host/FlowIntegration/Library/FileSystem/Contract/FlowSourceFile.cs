using Kuroe.FlowDescription.Description.Contract;

namespace Kuroe.Host.FlowIntegration.Library.FileSystem.Contract;

/// <summary>一个已读取的流程配置文件：绝对路径、相对配置目录的显示路径、类别与内容。</summary>
/// <param name="Path">文件绝对路径。</param>
/// <param name="DisplayPath">相对配置目录的路径，用于诊断与展示。</param>
/// <param name="Kind">文件类别。</param>
/// <param name="Nodes">节点库定义，流程文件为空。</param>
/// <param name="Flows">流程条目，节点库文件为空。</param>
public sealed record FlowSourceFile(
    string Path,
    string DisplayPath,
    FlowFileKind Kind,
    IReadOnlyList<NodeDefinitionDescription> Nodes,
    IReadOnlyList<FlowEntry> Flows);
