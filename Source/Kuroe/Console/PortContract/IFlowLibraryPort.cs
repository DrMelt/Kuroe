using ErrorOr;

namespace Kuroe.Console.PortContract;

/// <summary>一次流程导入的结果：安装目标的绝对路径、导入的流程数与节点定义数与逐条说明。
/// 说明文案由宿主给出，展示层原样写出。</summary>
/// <param name="Target">安装目标的绝对路径。</param>
/// <param name="Flows">导入的流程数。</param>
/// <param name="Nodes">导入的节点定义数。</param>
/// <param name="Notes">逐条说明，按宿主给出的顺序。</param>
internal sealed record FlowImportView(string Target, int Flows, int Nodes, IReadOnlyList<string> Notes);

/// <summary>流程库的维护入口：导入文件与重新读取都只转交宿主既有的流程库，装配规则与冲突判定不在这一层。</summary>
internal interface IFlowLibraryPort
{
    /// <summary>按文件路径安装节点库或流程文件，同名文件覆盖。</summary>
    /// <param name="source">文件路径，相对工作目录解析。</param>
    ErrorOr<FlowImportView> Import(string source);

    /// <summary>重新读取全部流程文件并装配，失败时保留当前状态。</summary>
    ErrorOr<Success> Reload();
}