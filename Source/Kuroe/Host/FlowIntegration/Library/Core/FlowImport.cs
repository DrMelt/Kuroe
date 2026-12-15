using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Host.FlowIntegration.Library;

/// <summary>一次导入的结果：安装目标的绝对路径、导入的流程与节点定义及逐条说明。</summary>
public sealed record FlowImport(
    string Target,
    IReadOnlyList<FlowName> Flows,
    IReadOnlyList<string> Nodes,
    IReadOnlyList<string> Notes);
