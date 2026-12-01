using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Maf.Definition;

/// <summary>容器实例边界：父容器、所属容器、实例版本来源与根级标记。</summary>
/// <param name="ParentContainer">父容器标识。</param>
/// <param name="Container">节点所属容器标识。</param>
/// <param name="GateSource">实例版本来源节点。</param>
/// <param name="GatePort">实例版本来源端口。</param>
/// <param name="ParentIsRoot">父容器是否根容器。</param>
/// <param name="Root">节点是否属于根实例。</param>
public sealed record MafInstanceBoundary(
    MafNodeId ParentContainer,
    MafNodeId Container,
    MafNodeId? GateSource,
    PortName? GatePort,
    bool ParentIsRoot,
    bool Root);